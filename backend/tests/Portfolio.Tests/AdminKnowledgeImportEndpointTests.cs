using System.Collections.Concurrent;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Portfolio.Api.Administration;
using Portfolio.Application.Administration;
using Portfolio.Application.Knowledge;
using Portfolio.Domain.Knowledge;
using Xunit;

namespace Portfolio.Tests;

public sealed class AdminKnowledgeImportEndpointTests
{
    [Fact]
    public async Task AnonymousOwnerAndWrongOriginRequestsAreRejected()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);

        using var anonymous = await client.GetAsync(
            $"/api/admin/knowledge/documents/{Guid.NewGuid()}/revisions/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var nonOwnerSignIn = await client.GetAsync("/test/sign-in/654321");
        var nonOwnerCookie = GetCookie(nonOwnerSignIn, "portfolio.admin.session");
        using var nonOwnerRequest = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/admin/knowledge/documents/{Guid.NewGuid()}/revisions/{Guid.NewGuid()}");
        nonOwnerRequest.Headers.Add("Cookie", nonOwnerCookie);
        using var nonOwnerResponse = await client.SendAsync(nonOwnerRequest);
        Assert.Equal(HttpStatusCode.Forbidden, nonOwnerResponse.StatusCode);

        var owner = await SignInAsync(client, 123456);
        using var forbidden = new HttpRequestMessage(HttpMethod.Post, "/api/admin/knowledge/documents");
        forbidden.Headers.Add("Cookie", owner.Cookies);
        forbidden.Headers.Add("Origin", "http://localhost:3000");
        forbidden.Headers.Add(AdminRequestSecurity.AntiforgeryHeaderName, owner.RequestToken);
        forbidden.Content = CreateUpload("synthetic");

        using var response = await client.SendAsync(forbidden);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("origin_rejected", await ReadCodeAsync(response));
        Assert.Empty(app.Services.GetRequiredService<FakeKnowledgeDocumentStore>().Revisions);
    }

    [Fact]
    public async Task InvalidEncodingAndOversizedRequestsHaveStableErrors()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        var owner = await SignInAsync(client, 123456);

        using var invalidEncoding = CreateImportRequest(owner, Guid.NewGuid(), new byte[] { 0xff, 0xfe });
        using var invalidResponse = await client.SendAsync(invalidEncoding);
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        Assert.Equal("invalid_encoding", await ReadCodeAsync(invalidResponse));

        using var oversized = new HttpRequestMessage(HttpMethod.Post, "/api/admin/knowledge/documents")
        {
            Content = new ByteArrayContent(new byte[AdminRequestSecurity.MaximumUploadEnvelopeBytes + 1])
        };
        oversized.Headers.Add("Cookie", owner.Cookies);
        oversized.Headers.Add("Origin", "http://127.0.0.1:3000");
        oversized.Headers.Add(AdminRequestSecurity.AntiforgeryHeaderName, owner.RequestToken);
        using var oversizedResponse = await client.SendAsync(oversized);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, oversizedResponse.StatusCode);
        Assert.Equal("request_too_large", await ReadCodeAsync(oversizedResponse));
    }

    [Fact]
    public async Task InvalidProjectMetadataDoesNotCreateADraft()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        var owner = await SignInAsync(client, 123456);
        using var request = CreateImportRequest(owner, Guid.NewGuid(), Encoding.UTF8.GetBytes("""
            ---
            project:
              id: INVALID
            ---
            # Synthetic body
            """));

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_project_metadata", await ReadCodeAsync(response));
        Assert.Empty(app.Services.GetRequiredService<FakeKnowledgeDocumentStore>().Revisions);
    }

    [Fact]
    public async Task ImportNormalizesMissingSourceAndReplaysOneDraft()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        var owner = await SignInAsync(client, 123456);
        var requestKey = Guid.NewGuid();

        using var firstRequest = CreateImportRequest(owner, requestKey,
            Encoding.UTF8.GetBytes("<script>synthetic</script>"));
        using var firstResponse = await client.SendAsync(firstRequest);
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        using var firstBody = JsonDocument.Parse(await firstResponse.Content.ReadAsStringAsync());
        var documentId = firstBody.RootElement.GetProperty("documentId").GetGuid();
        var revisionId = firstBody.RootElement.GetProperty("revisionId").GetGuid();

        using var replayRequest = CreateImportRequest(owner, requestKey,
            Encoding.UTF8.GetBytes("<script>synthetic</script>"));
        using var replayResponse = await client.SendAsync(replayRequest);
        Assert.Equal(HttpStatusCode.OK, replayResponse.StatusCode);
        using var replayBody = JsonDocument.Parse(await replayResponse.Content.ReadAsStringAsync());

        Assert.Equal(documentId, replayBody.RootElement.GetProperty("documentId").GetGuid());
        Assert.Equal(revisionId, replayBody.RootElement.GetProperty("revisionId").GetGuid());
        var store = app.Services.GetRequiredService<FakeKnowledgeDocumentStore>();
        Assert.Single(store.Revisions);
        Assert.Equal("owner-upload", store.Revisions[revisionId].Revision.SourceReference);

        using var changedRequest = CreateImportRequest(
            owner,
            requestKey,
            Encoding.UTF8.GetBytes("<script>changed synthetic content</script>"));
        using var changedResponse = await client.SendAsync(changedRequest);
        Assert.Equal(HttpStatusCode.Conflict, changedResponse.StatusCode);
        Assert.Equal("idempotency_conflict", await ReadCodeAsync(changedResponse));
        Assert.Single(store.Revisions);

        using var reviewRequest = new HttpRequestMessage(
            HttpMethod.Get, $"/api/admin/knowledge/documents/{documentId}/revisions/{revisionId}");
        reviewRequest.Headers.Add("Cookie", owner.Cookies);
        using var reviewResponse = await client.SendAsync(reviewRequest);
        Assert.Equal(HttpStatusCode.OK, reviewResponse.StatusCode);
        Assert.StartsWith("application/json", reviewResponse.Content.Headers.ContentType?.ToString());
        using var reviewBody = JsonDocument.Parse(await reviewResponse.Content.ReadAsStringAsync());
        Assert.Equal("<script>synthetic</script>", reviewBody.RootElement.GetProperty("content").GetString());
        Assert.Equal("owner-upload", reviewBody.RootElement.GetProperty("sourceReference").GetString());
    }

    [Fact]
    public async Task UnknownIdempotencyKeyAndInvalidMetadataAreRejected()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        var owner = await SignInAsync(client, 123456);

        using var invalid = CreateImportRequest(owner, Guid.Empty, Encoding.UTF8.GetBytes("synthetic"));
        using var invalidResponse = await client.SendAsync(invalid);
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        Assert.Equal("invalid_request", await ReadCodeAsync(invalidResponse));

        using var missingTitle = CreateUploadRequest(owner, Guid.NewGuid(), "synthetic");
        missingTitle.Content?.Dispose();
        var invalidForm = new MultipartFormDataContent();
        invalidForm.Add(new StringContent("es"), "locale");
        invalidForm.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("synthetic")), "file", "document.md");
        missingTitle.Content = invalidForm;
        using var invalidMetadataResponse = await client.SendAsync(missingTitle);
        Assert.Equal(HttpStatusCode.BadRequest, invalidMetadataResponse.StatusCode);
        Assert.Equal("invalid_document", await ReadCodeAsync(invalidMetadataResponse));
    }

    private static async Task<WebApplication> StartTestApp()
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
            DatabaseConnection = "Host=127.0.0.1;Database=portfolio_test;Username=test;Password=synthetic"
        };
        var availability = options.GetAvailability();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton(availability);
        builder.AddAdminRequestSecurity(options);
        builder.AddAdminAuthentication(options, availability);
        builder.Services.RemoveAll<IAdminMfaStore>();
        builder.Services.AddSingleton<IAdminMfaStore, CurrentCredentialMfaStore>();
        builder.Services.RemoveAll<IAdminTicketStore>();
        builder.Services.AddSingleton<FakeAdminTicketStore>();
        builder.Services.AddSingleton<IAdminTicketStore>(
            services => services.GetRequiredService<FakeAdminTicketStore>());
        builder.Services.RemoveAll<IAdminAuditStore>();
        builder.Services.AddSingleton<FakeAdminAuditStore>();
        builder.Services.AddSingleton<IAdminAuditStore>(
            services => services.GetRequiredService<FakeAdminAuditStore>());
        builder.Services.AddSingleton<FakeKnowledgeDocumentStore>();
        builder.Services.AddSingleton<IKnowledgeDocumentStore>(
            services => services.GetRequiredService<FakeKnowledgeDocumentStore>());
        builder.Services.AddSingleton<KnowledgeIngestion>();
        builder.Services.AddSingleton<KnowledgeDocumentWorkflow>();
        builder.Services.AddSingleton<FakeIdempotencyStore>();
        builder.Services.AddSingleton<IAdminIdempotencyStore>(
            services => services.GetRequiredService<FakeIdempotencyStore>());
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
                new Claim(ClaimTypes.NameIdentifier, userId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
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

    private static async Task<AuthenticatedOwner> SignInAsync(HttpClient client, long userId)
    {
        using var signIn = await client.GetAsync($"/test/sign-in/{userId}");
        var sessionCookie = GetCookie(signIn, "portfolio.admin.session");
        using var sessionRequest = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/session");
        sessionRequest.Headers.Add("Cookie", sessionCookie);
        using var session = await client.SendAsync(sessionRequest);
        var sessionContent = await session.Content.ReadAsStringAsync();
        Assert.True(session.IsSuccessStatusCode, $"Session request failed: {(int)session.StatusCode} {sessionContent}");
        using var body = JsonDocument.Parse(sessionContent);
        var token = body.RootElement.GetProperty("requestToken").GetString()
            ?? throw new InvalidOperationException("The test antiforgery token is missing.");
        var antiforgeryCookie = GetCookieByPrefix(session, ".AspNetCore.Antiforgery");
        return new AuthenticatedOwner($"{sessionCookie}; {antiforgeryCookie}", token);
    }

    private static HttpRequestMessage CreateImportRequest(
        AuthenticatedOwner owner,
        Guid requestKey,
        byte[] content)
    {
        var request = CreateUploadRequest(owner, requestKey, content);
        return request;
    }

    private static HttpRequestMessage CreateUploadRequest(
        AuthenticatedOwner owner,
        Guid requestKey,
        string content) => CreateUploadRequest(owner, requestKey, Encoding.UTF8.GetBytes(content));

    private static HttpRequestMessage CreateUploadRequest(
        AuthenticatedOwner owner,
        Guid requestKey,
        byte[] content)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/admin/knowledge/documents")
        {
            Content = CreateUpload(content)
        };
        request.Headers.Add("Cookie", owner.Cookies);
        request.Headers.Add("Origin", "http://127.0.0.1:3000");
        request.Headers.Add(AdminRequestSecurity.AntiforgeryHeaderName, owner.RequestToken);
        request.Headers.Add("Idempotency-Key", requestKey.ToString("D"));
        return request;
    }

    private static MultipartFormDataContent CreateUpload(string content)
        => CreateUpload(Encoding.UTF8.GetBytes(content));

    private static MultipartFormDataContent CreateUpload(byte[] content)
    {
        var form = new MultipartFormDataContent();
        form.Add(new StringContent("Synthetic document"), "title");
        form.Add(new StringContent("en"), "locale");
        form.Add(new ByteArrayContent(content), "file", "document.md");
        return form;
    }

    private static HttpClient CreateClient(WebApplication app)
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri("http://127.0.0.1:5080");
        return client;
    }

    private static string GetCookie(HttpResponseMessage response, string name) =>
        Assert.Single(response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith($"{name}=", StringComparison.Ordinal)).Split(';', 2)[0];

    private static string GetCookieByPrefix(HttpResponseMessage response, string prefix) =>
        Assert.Single(response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith(prefix, StringComparison.Ordinal)).Split(';', 2)[0];

    private static async Task<string?> ReadCodeAsync(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("code").GetString();
    }

    private sealed record AuthenticatedOwner(string Cookies, string RequestToken);

    private sealed class FakeKnowledgeDocumentStore : IKnowledgeDocumentStore
    {
        public Dictionary<Guid, KnowledgeRevisionReview> Revisions { get; } = [];
        public int AppendCount { get; private set; }

        public Task<KnowledgeDocumentPage> ListSummariesAsync(
            KnowledgeDocumentCursor? cursor,
            int limit,
            CancellationToken cancellationToken) =>
            Task.FromResult(new KnowledgeDocumentPage([], null, null));

        public Task<KnowledgeRevisionReview?> GetRevisionForReviewAsync(Guid documentId, Guid revisionId,
            CancellationToken cancellationToken)
        {
            Revisions.TryGetValue(revisionId, out var review);
            return Task.FromResult(review?.Revision.DocumentId == documentId ? review : null);
        }

        public Task<int> AppendDraftAsync(KnowledgeRevision revision, CancellationToken cancellationToken)
        {
            AppendCount++;
            var revisionNumber = Revisions.Values
                .Where(review => review.Revision.DocumentId == revision.DocumentId)
                .Select(review => review.RevisionNumber)
                .DefaultIfEmpty(0)
                .Max() + 1;
            Revisions[revision.Id] = new(revision, revisionNumber, DateTime.UtcNow, null, null, false);
            return Task.FromResult(revisionNumber);
        }

        public Task<bool> ApproveAsync(Guid revisionId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task<KnowledgeRevision?> GetApprovedUnindexedRevisionAsync(Guid revisionId,
            CancellationToken cancellationToken) => Task.FromResult<KnowledgeRevision?>(null);

        public Task<bool> StoreIndexAsync(Guid revisionId, IReadOnlyList<KnowledgeChunk> chunks,
            CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<bool> PublishAsync(Guid documentId, Guid revisionId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task<KnowledgeRetractionOutcome> RetractAsync(Guid documentId, CancellationToken cancellationToken) =>
            Task.FromResult(KnowledgeRetractionOutcome.NotFound);
    }

    private sealed class FakeIdempotencyStore : IAdminIdempotencyStore
    {
        private readonly ConcurrentDictionary<(long Owner, Guid Key), AdminIdempotencyRecord> _records = new();

        public Task<AdminIdempotencyClaim> TryClaimAsync(
            AdminIdempotencyRecord proposed,
            CancellationToken cancellationToken)
        {
            var key = (proposed.OwnerGitHubId, proposed.RequestKey);
            if (_records.TryAdd(key, proposed))
            {
                return Task.FromResult(new AdminIdempotencyClaim(AdminIdempotencyClaimStatus.Acquired, proposed));
            }

            var existing = _records[key];
            var same = existing.Operation == proposed.Operation &&
                existing.RequestFingerprint == proposed.RequestFingerprint &&
                existing.TargetDocumentId == proposed.TargetDocumentId &&
                existing.TargetRevisionId == proposed.TargetRevisionId;
            return Task.FromResult(new AdminIdempotencyClaim(
                same ? AdminIdempotencyClaimStatus.Existing : AdminIdempotencyClaimStatus.Conflict,
                existing));
        }

        public Task<AdminIdempotencyRecord> CompleteAsync(
            Guid recordId,
            AdminIdempotencyState state,
            AdminCommandOutcome outcome,
            DateTimeOffset updatedAt,
            CancellationToken cancellationToken)
        {
            var entry = _records.Single(pair => pair.Value.RecordId == recordId);
            var completed = entry.Value with
            {
                State = state,
                ResultCode = outcome.Code,
                ResultDocumentId = outcome.DocumentId,
                ResultRevisionId = outcome.RevisionId,
                UpdatedAt = updatedAt
            };
            _records[entry.Key] = completed;
            return Task.FromResult(completed);
        }

        public Task<int> PruneExpiredAsync(
            DateTimeOffset now,
            int batchSize,
            CancellationToken cancellationToken) => Task.FromResult(0);
    }

    private sealed class FakeAdminTicketStore : IAdminTicketStore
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
            if (!_sessions.TryGetValue(sessionKeyHash, out var session)) return Task.FromResult(false);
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

    private sealed class FakeAdminAuditStore : IAdminAuditStore
    {
        public Task AppendAsync(AdminAuditEvent auditEvent, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<AdminAuditEvent?> FindByRequestAsync(
            long actorGitHubId,
            Guid requestId,
            CancellationToken cancellationToken) => Task.FromResult<AdminAuditEvent?>(null);
    }
}
