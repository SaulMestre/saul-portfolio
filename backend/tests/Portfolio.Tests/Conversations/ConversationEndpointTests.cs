using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Portfolio.Api.Conversations;
using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;
using Portfolio.Tests.Ai;
using Xunit;

namespace Portfolio.Tests.Conversations;

public sealed class ConversationEndpointTests
{
    private const string Token = "synthetic-conversation-token-0123456789";
    private const string Peer = "203.0.113.7";

    [Fact]
    public async Task WithoutProviderConfigurationTheAssistantIsSafelyUnavailable()
    {
        await using var app = new Fixture(configure: false);

        var status = await app.Client.SendAsync(app.Request(HttpMethod.Get, "/api/conversations/status"));
        var send = await app.Send("hello");

        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        Assert.False((await Json(status)).GetProperty("available").GetBoolean());
        Assert.Equal(HttpStatusCode.ServiceUnavailable, send.StatusCode);
        Assert.Equal("conversation.unavailable", (await Json(send)).GetProperty("code").GetString());
        Assert.Contains(ConversationAvailability.LanguageModelReasonCode,
            Assert.Single(app.FailureLogger.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TestProvidersAreNotResolvableFromProductionComposition()
    {
        await using var app = new Fixture(configure: false, registerTestProvider: false, configureProviderSettings: true);

        var availability = app.Services.GetRequiredService<ConversationAvailability>();

        Assert.False(availability.IsAvailable);
        Assert.Equal(ConversationAvailability.LanguageModelReasonCode, availability.ReasonCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Bearer wrong-token-wrong-token-wrong-token-1")]
    [InlineData("Basic abc")]
    public async Task MissingOrInvalidBearerIsRejectedBeforeAnythingElse(string? authorization)
    {
        await using var app = new Fixture();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/conversations/messages")
        {
            Content = JsonContent.Create(new { requestId = Guid.NewGuid(), locale = "en", message = "hi" })
        };
        request.Headers.TryAddWithoutValidation("Authorization", authorization);
        request.Headers.Add(ConversationEndpoints.PeerHeader, Peer);

        var response = await app.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("conversation.proxy_unauthorized", (await Json(response)).GetProperty("code").GetString());
        Assert.Equal(0, app.Provider.Calls);
    }

    [Fact]
    public async Task MissingPeerMetadataFailsClosed()
    {
        await using var app = new Fixture();
        var request = app.Request(HttpMethod.Get, "/api/conversations/status", peer: null);

        var status = await app.Client.SendAsync(request);
        var send = await app.Send("hello", peer: null);

        Assert.False((await Json(status)).GetProperty("available").GetBoolean());
        Assert.Equal(HttpStatusCode.ServiceUnavailable, send.StatusCode);
        Assert.Equal(0, app.Provider.Calls);
    }

    [Fact]
    public async Task SupportedAnswerFollowsTheContractAndNeverExposesInternals()
    {
        await using var app = new Fixture();

        var status = await app.Client.SendAsync(app.Request(HttpMethod.Get, "/api/conversations/status"));
        var response = await app.Send("What is published?");
        var body = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(body).RootElement;

        Assert.True((await Json(status)).GetProperty("available").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("supported", json.GetProperty("outcome").GetString());
        Assert.Equal(1, json.GetProperty("sources").GetArrayLength());
        Assert.NotEqual(Guid.Empty, json.GetProperty("conversationId").GetGuid());
        Assert.DoesNotContain(Token, body, StringComparison.Ordinal);
        Assert.DoesNotContain(Peer, body, StringComparison.Ordinal);
        Assert.DoesNotContain("deterministic-test", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InsufficientKnowledgeIsAnOkOutcomeWithNullAnswer()
    {
        await using var app = new Fixture(items: 0);

        var json = await Json(await app.Send("anything"));

        Assert.Equal("insufficient_knowledge", json.GetProperty("outcome").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("answer").ValueKind);
    }

    [Fact]
    public async Task InvalidAndOversizedMessagesAreRejectedWithStableCodes()
    {
        await using var app = new Fixture();

        var invalid = await app.Send("hello", locale: "fr");
        var malformed = await app.Client.SendAsync(app.Request(HttpMethod.Post, "/api/conversations/messages",
            new StringContent("{not json", System.Text.Encoding.UTF8, "application/json")));
        var oversized = await app.Send(new string('x', ConversationLimits.MaximumMessageLength + 1));

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, oversized.StatusCode);
        Assert.Equal("conversation.message_too_large", (await Json(oversized)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task UnknownSessionReturnsNotFoundAndResetIsIdempotent()
    {
        await using var app = new Fixture();
        var first = await Json(await app.Send("hello"));
        var id = first.GetProperty("conversationId").GetGuid();

        var missing = await app.Send("again", conversationId: Guid.NewGuid());
        var reset = await app.Client.SendAsync(app.Request(HttpMethod.Delete, $"/api/conversations/{id}"));
        var resetAgain = await app.Client.SendAsync(app.Request(HttpMethod.Delete, $"/api/conversations/{id}"));
        var afterReset = await app.Send("again", conversationId: id);

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, resetAgain.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, afterReset.StatusCode);
    }

    [Fact]
    public async Task PeerLimitIsEnforcedPerTrustedPeerAndSpoofedForwardedHeadersAreIgnored()
    {
        await using var app = new Fixture();
        for (var index = 0; index < ConversationRateLimiter.PeerRequestsPerMinute; index++)
        {
            var request = app.Request(HttpMethod.Get, "/api/conversations/status");
            request.Headers.Add("X-Forwarded-For", $"198.51.100.{index}");
            Assert.Equal(HttpStatusCode.OK, (await app.Client.SendAsync(request)).StatusCode);
        }

        var limited = await app.Client.SendAsync(app.Request(HttpMethod.Get, "/api/conversations/status"));
        var other = await app.Client.SendAsync(app.Request(HttpMethod.Get, "/api/conversations/status", peer: "203.0.113.99"));

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("60", limited.Headers.RetryAfter?.Delta?.TotalSeconds.ToString());
        Assert.Equal("conversation.rate_limited", (await Json(limited)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
    }

    [Fact]
    public async Task ConversationMessageLimitIsEnforcedPerConversation()
    {
        await using var app = new Fixture();
        var id = (await Json(await app.Send("hello", peer: "203.0.113.1"))).GetProperty("conversationId").GetGuid();
        HttpStatusCode last = default;
        for (var index = 0; index < ConversationRateLimiter.ConversationMessagesPerMinute + 1; index++)
        {
            last = (await app.Send("again", conversationId: id, peer: $"203.0.113.{index + 10}")).StatusCode;
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }

    [Fact]
    public async Task BusyReturnsRetryAfterAndTimeoutMapsToGatewayTimeout()
    {
        var gate = new TaskCompletionSource();
        await using var busyApp = new Fixture(
            behavior: async (request, _) =>
            {
                await gate.Task;
                return LanguageModelResult.Success(
                    AssistantAnswerKind.Supported, "ok", [request.Evidence[0].Id], AiUsage.None);
            },
            maximumConcurrent: 1);
        var running = busyApp.Send("first", peer: "203.0.113.1");
        await ConversationSessionStoreTests.WaitUntilAsync(() => busyApp.Provider.Calls == 1);

        var busy = await busyApp.Send("second", peer: "203.0.113.2");
        gate.SetResult();
        await running;

        Assert.Equal(HttpStatusCode.ServiceUnavailable, busy.StatusCode);
        Assert.Equal("5", busy.Headers.RetryAfter?.Delta?.TotalSeconds.ToString());
        Assert.Equal("conversation.busy", (await Json(busy)).GetProperty("code").GetString());

        await using var timeoutApp = new Fixture(
            behavior: async (_, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return LanguageModelResult.Failed(AiProviderFailureKind.Unavailable);
            },
            timeoutSeconds: 1);
        var timeout = await timeoutApp.Send("slow");
        Assert.Equal(HttpStatusCode.GatewayTimeout, timeout.StatusCode);
        Assert.Equal("conversation.timeout", (await Json(timeout)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task ProviderFailuresNeverLeakVendorDetails()
    {
        await using var app = new Fixture(
            behavior: (_, _) => throw new HttpRequestException("vendor secret body sk-live-123"));

        var response = await app.Send("hello");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("sk-live", body, StringComparison.Ordinal);
        Assert.DoesNotContain("vendor", body, StringComparison.Ordinal);
        Assert.DoesNotContain("LanguageModel", body, StringComparison.Ordinal);
        Assert.Contains("LanguageModel", Assert.Single(app.FailureLogger.Messages), StringComparison.Ordinal);
        Assert.Contains("Unavailable", app.FailureLogger.Messages[0], StringComparison.Ordinal);
        Assert.DoesNotContain("sk-live", app.FailureLogger.Messages[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingPeerIsDiagnosedWithoutExposingTheReasonPublicly()
    {
        await using var app = new Fixture();

        var response = await app.Send("hello", peer: null);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("peer_metadata_missing", body, StringComparison.Ordinal);
        Assert.Contains("peer_metadata_missing", Assert.Single(app.FailureLogger.Messages),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConfiguredPeerAndGlobalLimitsAreEnforced()
    {
        await using var app = new Fixture(peerLimit: 1, globalLimit: 3);
        Assert.Equal(HttpStatusCode.OK, (await app.Client.SendAsync(app.Request(HttpMethod.Get,
            "/api/conversations/status"))).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await app.Client.SendAsync(app.Request(HttpMethod.Get,
            "/api/conversations/status"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await app.Client.SendAsync(app.Request(HttpMethod.Get,
            "/api/conversations/status", peer: "203.0.113.8"))).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await app.Client.SendAsync(app.Request(HttpMethod.Get,
            "/api/conversations/status", peer: "203.0.113.9"))).StatusCode);
    }

    [Fact]
    public async Task WithoutNegotiationTheVersionOneShapeIsUnchanged()
    {
        await using var app = new Fixture();

        var status = await Json(await app.Client.SendAsync(app.Request(HttpMethod.Get, "/api/conversations/status")));
        var answer = await Json(await app.Send("What is published?"));

        Assert.Equal(["available"], Names(status));
        Assert.Equal(["conversationId", "requestId", "outcome", "answer", "sources", "events"], Names(answer));
        Assert.Equal(["id", "title", "locale", "url"], Names(answer.GetProperty("sources")[0]));
    }

    [Fact]
    public async Task VersionTwoAddsOnlyResolvedOptionalExtensions()
    {
        await using var app = new Fixture(behavior: (request, _) => Task.FromResult(LanguageModelResult.Success(
            AssistantAnswerKind.Supported, "ok", [request.Evidence[0].Id], AiUsage.None,
            [new LanguageModelPresentation("projectDetail", ["professional-portfolio"])])));

        var status = await Json(await app.Client.SendAsync(
            app.Request(HttpMethod.Get, "/api/conversations/status", version: "2")));
        var answer = await Json(await app.Send("Which projects have you built?", version: "2"));
        var clarification = await Json(await app.Send("What does it use?", version: "2"));

        Assert.Equal(2, status.GetProperty("contractVersion").GetInt32());
        Assert.True(status.TryGetProperty("streamingAvailable", out _));
        var group = answer.GetProperty("sourceGroups")[0];
        Assert.Equal(answer.GetProperty("sources")[0].GetProperty("id").GetGuid(), group.GetProperty("passageIds")[0].GetGuid());
        Assert.False(group.TryGetProperty("url", out _));
        var view = answer.GetProperty("presentations")[0];
        Assert.Equal((1, "projectDetail"), (view.GetProperty("version").GetInt32(), view.GetProperty("kind").GetString()));
        Assert.Equal("professional-portfolio", view.GetProperty("data").GetProperty("id").GetString());
        Assert.False(answer.TryGetProperty("clarification", out _));
        Assert.Equal("subject", clarification.GetProperty("clarification").GetString());
        Assert.Equal("insufficient_knowledge", clarification.GetProperty("outcome").GetString());
        Assert.False(clarification.TryGetProperty("sourceGroups", out _));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("3")]
    [InlineData("two")]
    [InlineData("2, 2")]
    public async Task UnknownVersionIsRejectedBeforeAdmission(string version)
    {
        await using var app = new Fixture();

        var send = await app.Send("hello", version: version);
        var status = await app.Client.SendAsync(
            app.Request(HttpMethod.Get, "/api/conversations/status", version: version));

        Assert.Equal(HttpStatusCode.BadRequest, send.StatusCode);
        Assert.Equal("conversation.invalid_request", (await Json(send)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, status.StatusCode);
        Assert.Equal(0, app.Provider.Calls);
    }

    private static string[] Names(JsonElement element) =>
        [.. element.EnumerateObject().Select(property => property.Name)];

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private sealed class RecordingFailureLogger : ILogger<ConversationFailureLogger>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Assert.Null(exception);
            Messages.Add(formatter(state, exception));
        }
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly WebApplicationFactory<Program> _factory;

        public Fixture(
            bool configure = true,
            bool registerTestProvider = true,
            bool configureProviderSettings = false,
            int items = 1,
            Func<LanguageModelRequest, CancellationToken, Task<LanguageModelResult>>? behavior = null,
            int maximumConcurrent = 5,
            int timeoutSeconds = 20,
            int peerLimit = 10,
            int globalLimit = 60)
        {
            Provider = new DeterministicLanguageModelProvider { Behavior = behavior };
            var retriever = new ScriptedEvidenceRetriever();
            for (var index = 0; index < items; index++)
            {
                retriever.Items.Add(ScriptedEvidenceRetriever.Item());
            }

            _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, configuration) =>
                {
                    var values = new Dictionary<string, string?>();
                    values["Conversation:Enabled"] = "true";
                    values["ConversationProxy:SharedToken"] = Token;
                    values["Conversation:MaximumConcurrentConversations"] = maximumConcurrent.ToString();
                    values["Conversation:RequestTimeoutSeconds"] = timeoutSeconds.ToString();
                    values["Conversation:PeerRequestsPerMinute"] = peerLimit.ToString();
                    values["Conversation:GlobalRequestsPerMinute"] = globalLimit.ToString();
                    if (configure || configureProviderSettings)
                    {
                        values["Conversation:LanguageModel:Provider"] = DeterministicLanguageModelProviderFactory.Id;
                        values["Conversation:LanguageModel:Model"] = "synthetic-model";
                    }
                    configuration.AddInMemoryCollection(values);
                });
                builder.ConfigureTestServices(services =>
                {
                    services.AddSingleton<ILogger<ConversationFailureLogger>>(FailureLogger);
                    if (registerTestProvider)
                    {
                        services.AddSingleton<ILanguageModelProviderFactory>(
                            new DeterministicLanguageModelProviderFactory(Provider));
                        services.AddSingleton<IEvidenceRetriever>(retriever);
                    }
                });
            });
            Client = _factory.CreateClient();
        }

        public DeterministicLanguageModelProvider Provider { get; }

        public RecordingFailureLogger FailureLogger { get; } = new();

        public HttpClient Client { get; }

        public IServiceProvider Services => _factory.Services;

        public HttpRequestMessage Request(
            HttpMethod method, string path, HttpContent? content = null, string? peer = Peer,
            string? version = null)
        {
            var request = new HttpRequestMessage(method, path) { Content = content };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
            if (peer is not null)
            {
                request.Headers.Add(ConversationEndpoints.PeerHeader, peer);
            }

            if (version is not null)
            {
                request.Headers.TryAddWithoutValidation(ConversationContractVersion.Header, version);
            }

            return request;
        }

        public Task<HttpResponseMessage> Send(
            string message,
            Guid? conversationId = null,
            string locale = "en",
            string? peer = Peer,
            string? version = null) =>
            Client.SendAsync(Request(HttpMethod.Post, "/api/conversations/messages",
                JsonContent.Create(new { requestId = Guid.NewGuid(), conversationId, locale, message }), peer, version));

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await _factory.DisposeAsync();
        }
    }
}
