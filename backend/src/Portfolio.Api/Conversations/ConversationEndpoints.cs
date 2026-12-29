using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.Extensions.Primitives;
using Portfolio.Application.Conversations;

namespace Portfolio.Api.Conversations;

public static class ConversationEndpoints
{
    public const string PeerHeader = "X-Portfolio-Conversation-Peer";
    private const int MaximumPeerLength = 64;
    private const string PeerItemKey = "conversation.peer";

    public static void MapConversationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/conversations");
        group.WithRequestTimeout(TimeSpan.FromSeconds(65));
        group.AddEndpointFilter(AuthenticateAndLimitAsync);
        group.MapGet("/status", Status);
        group.MapPost("/messages", Send);
        group.MapDelete("/{conversationId:guid}", Reset);
    }

    private static async ValueTask<object?> AuthenticateAndLimitAsync(
        EndpointFilterInvocationContext invocation,
        EndpointFilterDelegate next)
    {
        var context = invocation.HttpContext;
        var options = context.RequestServices.GetRequiredService<ConversationOptions>();
        context.Response.Headers.CacheControl = "no-store";
        if (!HasValidBearer(context.Request.Headers.Authorization, options.ProxyToken))
        {
            ConversationObservability.RecordRejection("proxy_unauthorized");
            return Problem(401, "conversation.proxy_unauthorized", "Proxy authentication required");
        }

        var limiter = context.RequestServices.GetRequiredService<ConversationRateLimiter>();
        var peer = ReadPeer(context.Request.Headers[PeerHeader]);
        if (peer is not null)
        {
            context.Items[PeerItemKey] = peer;
        }

        if (!options.HasValidRateLimits)
        {
            return await next(invocation);
        }

        if (!limiter.TryAcquire("global", options.GlobalRequestsPerMinute) ||
            (peer is not null && !limiter.TryAcquire("peer:" + peer, options.PeerRequestsPerMinute)))
        {
            ConversationObservability.RecordRejection("rate_limited");
            ConversationContractVersion.TryRead(
                context.Request.Headers[ConversationContractVersion.Header], out var isVersionTwo);
            return ConversationProblem.RateLimited.ToResult(isVersionTwo);
        }

        return await next(invocation);
    }

    private static IResult Status(
        HttpContext context, ConversationAvailability availability, ConversationOptions options)
    {
        if (!ConversationContractVersion.TryRead(
            context.Request.Headers[ConversationContractVersion.Header], out var isVersionTwo))
        {
            return ConversationProblem.InvalidRequest.ToResult(isVersionTwo: false);
        }

        var available = availability.IsAvailable && context.Items.ContainsKey(PeerItemKey);
        return isVersionTwo
            ? Results.Ok(new
            {
                available,
                contractVersion = ConversationContractVersion.Current,
                streamingAvailable = available && options.StreamingEnabled
            })
            : Results.Ok(new { available });
    }

    private static async Task<IResult> Send(
        HttpContext context,
        ConversationAvailability availability,
        IServiceProvider services,
        ConversationRateLimiter limiter,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var hasKnownVersion = ConversationContractVersion.TryRead(
            context.Request.Headers[ConversationContractVersion.Header], out var isVersionTwo);
        if (!availability.IsAvailable || !context.Items.ContainsKey(PeerItemKey))
        {
            services.GetRequiredService<ConversationFailureLogger>().Unavailable(availability);
            return ConversationProblem.Unavailable.ToResult(isVersionTwo);
        }

        if (!hasKnownVersion)
        {
            return ConversationProblem.InvalidRequest.ToResult(isVersionTwo);
        }

        var options = services.GetRequiredService<ConversationOptions>();
        var streams = isVersionTwo && ConversationEventStream.IsRequested(context.Request);
        if (streams && !options.StreamingEnabled)
        {
            return Problem(406, "conversation.streaming_unavailable", "Streaming is not available");
        }

        SendBody? body;
        try
        {
            body = await context.Request.ReadFromJsonAsync<SendBody>(cancellationToken);
        }
        catch (Exception exception) when (exception is System.Text.Json.JsonException or BadHttpRequestException)
        {
            body = null;
        }

        if (body is null || body.Message is null)
        {
            return ConversationProblem.InvalidRequest.ToResult(isVersionTwo);
        }

        if (body.Message.Length > ConversationLimits.MaximumMessageLength)
        {
            return Problem(413, "conversation.message_too_large", "Message too large");
        }

        if (body.ConversationId is { } id &&
            !limiter.TryAcquire("conversation:" + id.ToString("N"), options.ConversationMessagesPerMinute))
        {
            ConversationObservability.RecordRejection("rate_limited");
            return ConversationProblem.RateLimited.ToResult(isVersionTwo);
        }

        var started = clock.GetTimestamp();
        var locale = body.Locale ?? string.Empty;
        var request = new ConversationRequest(body.RequestId, body.ConversationId, locale, body.Message);
        if (streams)
        {
            return await services.GetRequiredService<ConversationEventStream>()
                .SendAsync(context.Response, request, Record, cancellationToken);
        }

        var response = await services.GetRequiredService<ConversationService>().SendAsync(request, cancellationToken);
        Record(response);
        return ToResult(response, isVersionTwo);

        void Record(ConversationResponse completed) =>
            ConversationObservability.Record(completed.Outcome, locale, clock.GetElapsedTime(started));
    }
    private static async Task<IResult> Reset(
        Guid conversationId,
        HttpContext context,
        ConversationAvailability availability,
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        if (!availability.IsAvailable || !context.Items.ContainsKey(PeerItemKey))
        {
            services.GetRequiredService<ConversationFailureLogger>().Unavailable(availability);
            return ConversationProblem.Unavailable.ToResult(isVersionTwo: false);
        }

        await services.GetRequiredService<ConversationService>().ResetAsync(conversationId, cancellationToken);
        return Results.NoContent();
    }

    private static IResult ToResult(ConversationResponse response, bool isVersionTwo)
    {
        if (!response.Outcome.IsAnswerOutcome())
        {
            return ConversationProblem.For(response).ToResult(isVersionTwo);
        }

        return Results.Ok(isVersionTwo ? ConversationWire.VersionTwo(response) : ConversationWire.VersionOne(response));
    }
    private static IResult Problem(int status, string code, string title) => Results.Problem(
        statusCode: status,
        title: title,
        extensions: new Dictionary<string, object?> { ["code"] = code });

    private static string? ReadPeer(StringValues values)
    {
        if (values.Count != 1 || string.IsNullOrWhiteSpace(values[0]))
        {
            return null;
        }

        var value = values[0]!.Trim();
        return value.Length <= MaximumPeerLength && value.All(character => char.IsAsciiLetterOrDigit(character) ||
            character is '.' or ':' or '-' or '_') ? value : null;
    }

    private static bool HasValidBearer(StringValues header, string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length < ConversationOptions.MinimumProxyTokenLength ||
            header.Count != 1 || header[0] is not { } value ||
            !value.StartsWith("Bearer ", StringComparison.Ordinal))
        {
            return false;
        }

        var actual = Encoding.UTF8.GetBytes(value["Bearer ".Length..]);
        var expected = Encoding.UTF8.GetBytes(token);
        return actual.Length == expected.Length && CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private sealed record SendBody(Guid RequestId, Guid? ConversationId, string? Locale, string? Message);
}
