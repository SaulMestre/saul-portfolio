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
using Xunit;

namespace Portfolio.Tests;

public sealed class AdminKnowledgeListEndpointTests
{
    [Fact]
    public async Task ListRequiresOwnerAndReturnsBoundedContentFreeSummaries()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        const string path = "/api/admin/knowledge/documents?limit=1";

        using var anonymous = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var nonOwnerSignIn = await client.GetAsync("/test/sign-in/654321");
        var nonOwnerCookie = GetCookie(nonOwnerSignIn, "portfolio.admin.session");
        using var forbiddenRequest = CreateListRequest(path, nonOwnerCookie);
        using var forbidden = await client.SendAsync(forbiddenRequest);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var owner = await SignInAsync(client, 123456);
        using var request = CreateListRequest(path, owner);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("noindex, nofollow", response.Headers.GetValues("X-Robots-Tag").Single());
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var summary = Assert.Single(body.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal("Synthetic title", summary.GetProperty("title").GetString());
        Assert.Equal("draft", summary.GetProperty("latestRevisionState").GetString());
        Assert.Equal("not_published", summary.GetProperty("publicationStatus").GetString());
        Assert.False(summary.TryGetProperty("content", out _));
        Assert.DoesNotContain("private synthetic body", body.RootElement.ToString());
        Assert.Equal(1, app.Services.GetRequiredService<FakeKnowledgeDocumentStore>().LastLimit);

        using var defaultRequest = CreateListRequest("/api/admin/knowledge/documents", owner);
        using var defaultResponse = await client.SendAsync(defaultRequest);
        Assert.Equal(HttpStatusCode.OK, defaultResponse.StatusCode);
        Assert.Equal(20, app.Services.GetRequiredService<FakeKnowledgeDocumentStore>().LastLimit);
    }

    [Fact]
    public async Task InvalidLimitsAndCursorsAreRejectedBeforeQueryingTheStore()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        var owner = await SignInAsync(client, 123456);

        foreach (var query in new[] { "limit=0", "limit=51", "limit=abc", "limit=1&limit=2", "cursor=", "cursor=bad!" })
        {
            using var request = CreateListRequest($"/api/admin/knowledge/documents?{query}", owner);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("invalid_request", await ReadCodeAsync(response));
        }

        Assert.Equal(0, app.Services.GetRequiredService<FakeKnowledgeDocumentStore>().CallCount);
    }

    [Fact]
    public async Task CursorRoundTripsAndDatabaseFailureIsUnavailable()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        var owner = await SignInAsync(client, 123456);
        var store = app.Services.GetRequiredService<FakeKnowledgeDocumentStore>();
        var cursor = new KnowledgeDocumentCursor(
            DateTime.SpecifyKind(new DateTime(2026, 12, 7, 12, 30, 0), DateTimeKind.Utc),
            Guid.NewGuid(),
            KnowledgeDocumentCursorDirection.Before);
        store.Page = new KnowledgeDocumentPage(
            [],
            new KnowledgeDocumentCursor(cursor.CreatedAt, cursor.DocumentId, KnowledgeDocumentCursorDirection.After),
            cursor);

        using var firstRequest = CreateListRequest("/api/admin/knowledge/documents?limit=50", owner);
        using var firstResponse = await client.SendAsync(firstRequest);
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(50, store.LastLimit);
        using var firstBody = JsonDocument.Parse(await firstResponse.Content.ReadAsStringAsync());
        var nextCursor = firstBody.RootElement.GetProperty("nextCursor").GetString();
        var previousCursor = firstBody.RootElement.GetProperty("previousCursor").GetString();
        Assert.NotNull(nextCursor);
        Assert.NotNull(previousCursor);

        using var nextRequest = CreateListRequest(
            $"/api/admin/knowledge/documents?cursor={nextCursor}",
            owner);
        using var nextResponse = await client.SendAsync(nextRequest);
        Assert.Equal(HttpStatusCode.OK, nextResponse.StatusCode);
        Assert.Equal(cursor.CreatedAt, store.LastCursor?.CreatedAt);
        Assert.Equal(cursor.DocumentId, store.LastCursor?.DocumentId);
        Assert.Equal(KnowledgeDocumentCursorDirection.After, store.LastCursor?.Direction);

        store.FailWithDatabaseUnavailable = true;
        using var unavailableRequest = CreateListRequest("/api/admin/knowledge/documents", owner);
        using var unavailable = await client.SendAsync(unavailableRequest);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.Equal("admin_unavailable", await ReadCodeAsync(unavailable));
        Assert.DoesNotContain("synthetic database unavailable", await unavailable.Content.ReadAsStringAsync());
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
        builder.Services.AddSingleton<IAdminAuditStore, FakeAdminAuditStore>();
        builder.Services.AddSingleton<FakeKnowledgeDocumentStore>();
        builder.Services.AddSingleton<IKnowledgeDocumentStore>(
            services => services.GetRequiredService<FakeKnowledgeDocumentStore>());
        builder.Services.AddSingleton<KnowledgeDocumentWorkflow>();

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

    private static HttpRequestMessage CreateListRequest(string path, AuthenticatedOwner owner)
        => CreateListRequest(path, owner.Cookies);

    private static HttpRequestMessage CreateListRequest(string path, string cookies)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Cookie", cookies);
        return request;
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
        private readonly KnowledgeDocumentSummary _summary = new(
            Guid.NewGuid(),
            "Synthetic title",
            "en",
            null,
            null,
            Guid.NewGuid(),
            1,
            KnowledgeLatestRevisionState.Draft,
            KnowledgePublicationStatus.NotPublished,
            DateTime.SpecifyKind(new DateTime(2026, 12, 7), DateTimeKind.Utc),
            null,
            null);

        public KnowledgeDocumentPage Page { get; set; }
        public int CallCount { get; private set; }
        public int LastLimit { get; private set; }
        public KnowledgeDocumentCursor? LastCursor { get; private set; }
        public bool FailWithDatabaseUnavailable { get; set; }

        public FakeKnowledgeDocumentStore()
        {
            Page = new KnowledgeDocumentPage([_summary], null, null);
        }

        public Task<KnowledgeDocumentPage> ListSummariesAsync(
            KnowledgeDocumentCursor? cursor,
            int limit,
            CancellationToken cancellationToken)
        {
            CallCount++;
            LastLimit = limit;
            LastCursor = cursor;
            if (FailWithDatabaseUnavailable)
            {
                throw new NpgsqlException("synthetic database unavailable");
            }

            return Task.FromResult(Page);
        }

        public Task<KnowledgeRevisionReview?> GetRevisionForReviewAsync(
            Guid documentId,
            Guid revisionId,
            CancellationToken cancellationToken) => Task.FromResult<KnowledgeRevisionReview?>(null);

        public Task<int> AppendDraftAsync(KnowledgeRevision revision, CancellationToken cancellationToken) =>
            Task.FromResult(1);

        public Task<bool> ApproveAsync(Guid revisionId, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<KnowledgeRevision?> GetApprovedUnindexedRevisionAsync(
            Guid revisionId,
            CancellationToken cancellationToken) => Task.FromResult<KnowledgeRevision?>(null);

        public Task<bool> StoreIndexAsync(
            Guid revisionId,
            IReadOnlyList<KnowledgeChunk> chunks,
            CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<bool> PublishAsync(
            Guid documentId,
            Guid revisionId,
            CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<KnowledgeRetractionOutcome> RetractAsync(
            Guid documentId,
            CancellationToken cancellationToken) => Task.FromResult(KnowledgeRetractionOutcome.NotFound);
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
