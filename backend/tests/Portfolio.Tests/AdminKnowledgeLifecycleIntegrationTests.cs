using System.Collections.Concurrent;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Portfolio.Api.Administration;
using Portfolio.Application.Administration;
using Portfolio.Application.Knowledge;
using Portfolio.Domain.Knowledge;
using Portfolio.Infrastructure.Administration;
using Portfolio.Infrastructure.Knowledge;
using Portfolio.Infrastructure.Projects;
using Xunit;

namespace Portfolio.Tests;

public sealed class AdminKnowledgeLifecycleIntegrationTests
{
    [Fact]
    public async Task DuplicateProjectIdentifierReturnsConflictWithoutReplacingPublication()
    {
        await using var operatorSource = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        await using var readerSource = OpenTestSource("KNOWLEDGE_TEST_READER");
        await using var app = await StartTestApp(GetTestConnectionString("KNOWLEDGE_TEST_OPERATOR"));
        using var client = CreateClient(app);
        var owner = await SignInAsync(client);
        var store = new PostgresKnowledgeDocumentStore(operatorSource);
        var projects = new PostgresPublishedProjectReader(readerSource);
        var metadata = new ProjectMetadata(
            "endpoint-conflict",
            new("Endpoint project", "Summary", "Detail"),
            new("Proyecto de endpoint", "Resumen", "Detalle"),
            [".NET"]);
        const string content = "---\nproject metadata\n---\nApproved body.";
        var first = ProjectRevision(Guid.NewGuid(), metadata, content);
        var second = ProjectRevision(Guid.NewGuid(), metadata, content);
        await store.AppendDraftAsync(first, CancellationToken.None);
        await store.AppendDraftAsync(second, CancellationToken.None);
        Assert.True(await store.ApproveAsync(first.Id, CancellationToken.None));
        Assert.True(await store.StoreIndexAsync(
            first.Id,
            KnowledgeChunker.Split(first, CancellationToken.None),
            CancellationToken.None));
        Assert.True(await store.PublishAsync(first.DocumentId, first.Id, CancellationToken.None));

        using var response = await SendActionAsync(
            client,
            owner,
            Guid.NewGuid(),
            PublishPath(second.DocumentId, second.Id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("project_id_conflict", await ReadCodeAsync(response));
        var published = Assert.Single(await projects.ListAsync(CancellationToken.None),
            project => project.Metadata.Id == metadata.Id);
        Assert.Equal(first.DocumentId, published.SourceDocumentId);
    }
    [Fact]
    public async Task PublishReindexAndRetractAreConfirmedIdempotentAndRespectPublicVisibility()
    {
        await using var operatorSource = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        await using var readerSource = OpenTestSource("KNOWLEDGE_TEST_READER");
        await using var app = await StartTestApp(GetTestConnectionString("KNOWLEDGE_TEST_OPERATOR"));
        using var client = CreateClient(app);
        var owner = await SignInAsync(client);
        var store = new PostgresKnowledgeDocumentStore(operatorSource);
        var reader = new PostgresPublishedKnowledgeReader(readerSource);
        var workflow = new KnowledgeDocumentWorkflow(store);
        var documentId = Guid.NewGuid();
        var first = Revision(documentId, "Initial published synthetic content.");
        await store.AppendDraftAsync(first, CancellationToken.None);
        var firstChunk = Assert.Single(KnowledgeChunker.Split(first, CancellationToken.None));

        var publishKey = Guid.NewGuid();
        using var published = await SendActionAsync(
            client, owner, publishKey, PublishPath(documentId, first.Id));
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        Assert.Equal("published", await ReadCodeAsync(published));
        Assert.NotNull(await reader.FetchAsync(firstChunk.Id, CancellationToken.None));

        using var publishReplay = await SendActionAsync(
            client, owner, publishKey, PublishPath(documentId, first.Id));
        Assert.Equal(HttpStatusCode.OK, publishReplay.StatusCode);
        Assert.Equal("published", await ReadCodeAsync(publishReplay));
        Assert.Equal(1, await CountAuditEventsAsync(operatorSource, publishKey));

        var reindexKey = Guid.NewGuid();
        using var staged = await SendActionAsync(
            client, owner, reindexKey, ReindexPath(documentId, first.Id));
        Assert.Equal(HttpStatusCode.Created, staged.StatusCode);
        using var stagedBody = JsonDocument.Parse(await staged.Content.ReadAsStringAsync());
        var replacementId = stagedBody.RootElement.GetProperty("revisionId").GetGuid();
        var replacement = Assert.IsType<KnowledgeRevisionReview>(
            await workflow.ReviewAsync(documentId, replacementId, CancellationToken.None));
        var replacementChunk = Assert.Single(
            KnowledgeChunker.Split(replacement.Revision, CancellationToken.None));
        Assert.False(replacement.IsPublished);
        Assert.Null(replacement.ApprovedAt);
        Assert.NotNull(await reader.FetchAsync(firstChunk.Id, CancellationToken.None));
        Assert.Null(await reader.FetchAsync(replacementChunk.Id, CancellationToken.None));

        using var stagedReplay = await SendActionAsync(
            client, owner, reindexKey, ReindexPath(documentId, first.Id));
        Assert.Equal(HttpStatusCode.OK, stagedReplay.StatusCode);
        using var replayBody = JsonDocument.Parse(await stagedReplay.Content.ReadAsStringAsync());
        Assert.Equal(replacementId, replayBody.RootElement.GetProperty("revisionId").GetGuid());
        Assert.Equal(1, await CountAuditEventsAsync(operatorSource, reindexKey));

        using var publishReplacement = await SendActionAsync(
            client, owner, Guid.NewGuid(), PublishPath(documentId, replacementId));
        Assert.Equal(HttpStatusCode.OK, publishReplacement.StatusCode);
        Assert.Null(await reader.FetchAsync(firstChunk.Id, CancellationToken.None));
        Assert.NotNull(await reader.FetchAsync(replacementChunk.Id, CancellationToken.None));

        var retractKey = Guid.NewGuid();
        using var retracted = await SendActionAsync(
            client, owner, retractKey, $"/api/admin/knowledge/documents/{documentId}/retract");
        Assert.Equal(HttpStatusCode.OK, retracted.StatusCode);
        Assert.Equal("retracted", await ReadCodeAsync(retracted));
        Assert.Null(await reader.FetchAsync(replacementChunk.Id, CancellationToken.None));

        using var retractReplay = await SendActionAsync(
            client, owner, retractKey, $"/api/admin/knowledge/documents/{documentId}/retract");
        Assert.Equal(HttpStatusCode.OK, retractReplay.StatusCode);
        Assert.Equal("retracted", await ReadCodeAsync(retractReplay));
        Assert.Equal(1, await CountAuditEventsAsync(operatorSource, retractKey));
    }

    [Fact]
    public async Task IndexingFailureKeepsThePreviousPublicationAndRecordsRejectedOutcome()
    {
        await using var operatorSource = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        await using var readerSource = OpenTestSource("KNOWLEDGE_TEST_READER");
        await using var app = await StartTestApp(GetTestConnectionString("KNOWLEDGE_TEST_OPERATOR"));
        using var client = CreateClient(app);
        var owner = await SignInAsync(client);
        var store = new PostgresKnowledgeDocumentStore(operatorSource);
        var reader = new PostgresPublishedKnowledgeReader(readerSource);
        var documentId = Guid.NewGuid();
        var publishedRevision = Revision(documentId, "Existing published synthetic content.");
        var replacementRevision = Revision(documentId, "Replacement synthetic content.");
        var publishedChunk = Assert.Single(
            KnowledgeChunker.Split(publishedRevision, CancellationToken.None));
        var collidingChunkId = Assert.Single(
            KnowledgeChunker.Split(replacementRevision, CancellationToken.None)).Id;

        await store.AppendDraftAsync(publishedRevision, CancellationToken.None);
        Assert.True(await store.ApproveAsync(publishedRevision.Id, CancellationToken.None));
        Assert.True(await store.StoreIndexAsync(
            publishedRevision.Id,
            [publishedChunk with { Id = collidingChunkId }],
            CancellationToken.None));
        Assert.True(await store.PublishAsync(documentId, publishedRevision.Id, CancellationToken.None));
        await store.AppendDraftAsync(replacementRevision, CancellationToken.None);

        var requestKey = Guid.NewGuid();
        using var response = await SendActionAsync(
            client, owner, requestKey, PublishPath(documentId, replacementRevision.Id));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("indexing_rejected", await ReadCodeAsync(response));
        Assert.NotNull(await reader.FetchAsync(collidingChunkId, CancellationToken.None));
        var current = Assert.IsType<PublishedPassage>(
            await reader.FetchAsync(collidingChunkId, CancellationToken.None));
        Assert.Equal(publishedRevision.Id, current.RevisionId);
        Assert.Equal(publishedRevision.Content, current.Text);
        Assert.Equal("indexing_rejected", await ReadAuditOutcomeAsync(operatorSource, requestKey));
    }

    [Fact]
    public async Task StaleReindexAndConcurrentDuplicatePublishReturnStableOutcomes()
    {
        await using var operatorSource = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        await using var readerSource = OpenTestSource("KNOWLEDGE_TEST_READER");
        await using var app = await StartTestApp(GetTestConnectionString("KNOWLEDGE_TEST_OPERATOR"));
        using var client = CreateClient(app);
        var owner = await SignInAsync(client);
        var store = new PostgresKnowledgeDocumentStore(operatorSource);
        var reader = new PostgresPublishedKnowledgeReader(readerSource);
        var revision = Revision(Guid.NewGuid(), "Concurrent synthetic document.");
        await store.AppendDraftAsync(revision, CancellationToken.None);

        using var missingRevision = await SendActionAsync(
            client,
            owner,
            Guid.NewGuid(),
            PublishPath(revision.DocumentId, Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.NotFound, missingRevision.StatusCode);
        Assert.Equal("revision_not_found", await ReadCodeAsync(missingRevision));

        using var staleReindex = await SendActionAsync(
            client, owner, Guid.NewGuid(), ReindexPath(revision.DocumentId, revision.Id));
        Assert.Equal(HttpStatusCode.Conflict, staleReindex.StatusCode);
        Assert.Equal("revision_not_approved", await ReadCodeAsync(staleReindex));

        var publishKey = Guid.NewGuid();
        var path = PublishPath(revision.DocumentId, revision.Id);
        var responses = await Task.WhenAll(
            SendActionAsync(client, owner, publishKey, path),
            SendActionAsync(client, owner, publishKey, path));
        using var first = responses[0];
        using var concurrent = responses[1];
        var statuses = new[] { first.StatusCode, concurrent.StatusCode };
        Assert.Contains(HttpStatusCode.OK, statuses);
        Assert.All(statuses, status => Assert.Contains(
            status,
            new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));

        using var replay = await SendActionAsync(client, owner, publishKey, path);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        var chunk = Assert.Single(KnowledgeChunker.Split(revision, CancellationToken.None));
        Assert.NotNull(await reader.FetchAsync(chunk.Id, CancellationToken.None));
        Assert.Equal(1, await CountAuditEventsAsync(operatorSource, publishKey));
    }

    private static NpgsqlDataSource OpenTestSource(string variable) =>
        NpgsqlDataSource.Create(GetTestConnectionString(variable));

    private static string GetTestConnectionString(string variable)
    {
        var value = Environment.GetEnvironmentVariable(variable)
            ?? throw new InvalidOperationException("Run the isolated knowledge database test script.");
        var settings = new NpgsqlConnectionStringBuilder(value);
        if (settings.Host != "127.0.0.1" || settings.Database != "portfolio_knowledge_clean" ||
            settings.Username is not ("knowledge_test_operator" or "knowledge_test_public"))
        {
            throw new InvalidOperationException("Lifecycle tests require the disposable local database.");
        }

        return value;
    }

    private static async Task<WebApplication> StartTestApp(string connectionString)
    {
        var options = new AdminOptions
        {
            Enabled = true,
            GitHub = new AdminGitHubOptions
            {
                ClientId = "synthetic-client",
                ClientSecret = "synthetic-secret",
                OwnerUserId = "123456",
                CallbackUrl = "http://127.0.0.1:5080/signin-github"
            },
            Mfa = new AdminMfaOptions
            {
                Secret = "JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP",
                CredentialVersion = 1
            },
            FrontendOrigin = "http://127.0.0.1:3000",
            DatabaseConnection = connectionString
        };
        var availability = options.GetAvailability();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton(availability);
        builder.AddAdminRequestSecurity(options);
        builder.AddAdminAuthentication(options, availability);
        builder.Services.RemoveAll<NpgsqlDataSource>();
        builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
        builder.Services.RemoveAll<IAdminTicketStore>();
        builder.Services.AddSingleton<TestAdminTicketStore>();
        builder.Services.AddSingleton<IAdminTicketStore>(
            services => services.GetRequiredService<TestAdminTicketStore>());
        builder.Services.AddSingleton<IKnowledgeDocumentStore, PostgresKnowledgeDocumentStore>();
        builder.Services.AddSingleton<KnowledgeIngestion>();
        builder.Services.AddSingleton<KnowledgeDocumentWorkflow>();
        builder.Services.AddSingleton<IAdminIdempotencyStore, PostgresAdminIdempotencyStore>();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<AdminCommandCoordinator>();

        var app = builder.Build();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAdminCookieAuthentication(availability);
        app.UseAdminRequestSecurity(options, availability);
        app.UseAuthorization();
        app.MapAdminEndpoints(options);
        app.MapGet("/test/sign-in/{userId:long}", async (HttpContext context, long userId) =>
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(
                    ClaimTypes.NameIdentifier,
                    userId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, "synthetic-owner"),
                new Claim(AdminAuthentication.MfaVerifiedClaim, "true"),
                new Claim(AdminAuthentication.CredentialVersionClaim, "1")
            ], AdminAuthentication.CookieScheme));
            await context.SignInAsync(
                AdminAuthentication.CookieScheme,
                principal,
                new AuthenticationProperties { IssuedUtc = DateTimeOffset.UtcNow });
            return Results.NoContent();
        });
        await app.StartAsync();
        return app;
    }

    private static async Task<AuthenticatedOwner> SignInAsync(HttpClient client)
    {
        using var signIn = await client.GetAsync("/test/sign-in/123456");
        var sessionCookie = GetCookie(signIn, "portfolio.admin.session");
        using var sessionRequest = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/session");
        sessionRequest.Headers.Add("Cookie", sessionCookie);
        using var session = await client.SendAsync(sessionRequest);
        var content = await session.Content.ReadAsStringAsync();
        Assert.True(session.IsSuccessStatusCode, $"Owner session failed: {(int)session.StatusCode} {content}");
        using var body = JsonDocument.Parse(content);
        var token = body.RootElement.GetProperty("requestToken").GetString()
            ?? throw new InvalidOperationException("The test antiforgery token is missing.");
        var antiforgeryCookie = GetCookieByPrefix(session, ".AspNetCore.Antiforgery");
        return new AuthenticatedOwner($"{sessionCookie}; {antiforgeryCookie}", token);
    }

    private static async Task<HttpResponseMessage> SendActionAsync(
        HttpClient client,
        AuthenticatedOwner owner,
        Guid requestKey,
        string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("Cookie", owner.Cookies);
        request.Headers.Add("Origin", "http://127.0.0.1:3000");
        request.Headers.Add(AdminRequestSecurity.AntiforgeryHeaderName, owner.RequestToken);
        request.Headers.Add("Idempotency-Key", requestKey.ToString("D"));
        return await client.SendAsync(request);
    }

    private static HttpClient CreateClient(WebApplication app)
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri("http://127.0.0.1:5080");
        return client;
    }

    private static KnowledgeRevision Revision(Guid documentId, string content) =>
        new(documentId, Guid.NewGuid(), "Synthetic lifecycle document", "en", "owner-upload", content);

    private static KnowledgeRevision ProjectRevision(
        Guid documentId,
        ProjectMetadata metadata,
        string content) => new(
            documentId,
            Guid.NewGuid(),
            "Synthetic project document",
            "en",
            "owner-upload",
            content,
            metadata,
            content.IndexOf("Approved", StringComparison.Ordinal));

    private static string PublishPath(Guid documentId, Guid revisionId) =>
        $"/api/admin/knowledge/documents/{documentId}/revisions/{revisionId}/publish";

    private static string ReindexPath(Guid documentId, Guid revisionId) =>
        $"/api/admin/knowledge/documents/{documentId}/revisions/{revisionId}/reindex";

    private static string GetCookie(HttpResponseMessage response, string name) =>
        Assert.Single(response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith($"{name}=", StringComparison.Ordinal)).Split(';', 2)[0];

    private static string GetCookieByPrefix(HttpResponseMessage response, string prefix) =>
        Assert.Single(response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith(prefix, StringComparison.Ordinal)).Split(';', 2)[0];

    private static async Task<string> ReadCodeAsync(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("code").GetString()
            ?? throw new InvalidOperationException("The lifecycle response has no result code.");
    }

    private static async Task<int> CountAuditEventsAsync(NpgsqlDataSource source, Guid requestKey)
    {
        await using var command = source.CreateCommand("""
            SELECT count(*) FROM administration.audit_events WHERE request_id = @request
            """);
        command.Parameters.AddWithValue("request", requestKey);
        return Convert.ToInt32(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static async Task<string> ReadAuditOutcomeAsync(NpgsqlDataSource source, Guid requestKey)
    {
        await using var command = source.CreateCommand("""
            SELECT outcome FROM administration.audit_events WHERE request_id = @request
            """);
        command.Parameters.AddWithValue("request", requestKey);
        return Assert.IsType<string>(await command.ExecuteScalarAsync());
    }

    private sealed record AuthenticatedOwner(string Cookies, string RequestToken);

    private sealed class TestAdminTicketStore : IAdminTicketStore
    {
        private readonly ConcurrentDictionary<string, AdminTicketSession> _sessions = new();

        public Task<AdminTicketSession?> GetAsync(
            string sessionKeyHash,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            _sessions.TryGetValue(sessionKeyHash, out var session);
            return Task.FromResult(session is not null &&
                session.IdleExpiresAt > now &&
                session.AbsoluteExpiresAt > now
                ? session
                : null);
        }

        public Task StoreAsync(AdminTicketSession session, CancellationToken cancellationToken)
        {
            _sessions[session.SessionKeyHash] = session;
            return Task.CompletedTask;
        }

        public Task<bool> RenewAsync(
            string sessionKeyHash,
            byte[] ticket,
            DateTimeOffset lastActivityAt,
            DateTimeOffset idleExpiresAt,
            CancellationToken cancellationToken)
        {
            if (!_sessions.TryGetValue(sessionKeyHash, out var session))
            {
                return Task.FromResult(false);
            }

            _sessions[sessionKeyHash] = session with
            {
                Ticket = ticket,
                LastActivityAt = lastActivityAt,
                IdleExpiresAt = idleExpiresAt
            };
            return Task.FromResult(true);
        }

        public Task<bool> RemoveAsync(string sessionKeyHash, CancellationToken cancellationToken) =>
            Task.FromResult(_sessions.TryRemove(sessionKeyHash, out _));

        public Task<int> PruneExpiredAsync(
            DateTimeOffset now,
            int batchSize,
            CancellationToken cancellationToken) => Task.FromResult(0);
    }
}
