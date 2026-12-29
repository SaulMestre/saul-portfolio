using Portfolio.Application.Conversations;

namespace Portfolio.Api.Conversations;

/// <summary>Safe public description of a failed request, shared by the JSON and event stream transports.</summary>
internal sealed record ConversationProblem(int Status, string Code, string Title)
{
    private const int BusyRetrySeconds = 5;
    private const int RateLimitRetrySeconds = 60;

    public static ConversationProblem InvalidRequest { get; } =
        new(400, "conversation.invalid_request", "Invalid request")
        {
            Category = ConversationFailureCategory.InvalidRequest
        };

    public static ConversationProblem RateLimited { get; } =
        new(429, "conversation.rate_limited", "Too many requests")
        {
            Category = ConversationFailureCategory.RateLimited,
            RetryAfterSeconds = RateLimitRetrySeconds
        };

    public static ConversationProblem Unavailable { get; } =
        new(503, "conversation.unavailable", "Assistant unavailable")
        {
            Category = ConversationFailureCategory.Unavailable
        };

    public ConversationFailureCategory? Category { get; init; }

    public int? RetryAfterSeconds { get; init; }

    public static ConversationProblem For(ConversationResponse response) => response.Outcome switch
    {
        AssistantOutcome.InvalidRequest => InvalidRequest,
        AssistantOutcome.ExpiredSession => new(404, "conversation.session_expired", "Session expired"),
        AssistantOutcome.RequestInProgress => new(409, "conversation.request_in_progress", "Request in progress"),
        AssistantOutcome.RateLimited => RateLimited,
        AssistantOutcome.Busy => new(503, "conversation.busy", "Assistant busy")
        {
            Category = response.FailureCategory ?? ConversationFailureCategory.Unavailable,
            RetryAfterSeconds = response.RetryAfterSeconds ?? BusyRetrySeconds
        },
        AssistantOutcome.Timeout => new(504, "conversation.timeout", "Assistant timed out")
        {
            Category = ConversationFailureCategory.Timeout
        },
        _ => Unavailable with
        {
            Category = response.FailureCategory ?? ConversationFailureCategory.Unavailable,
            RetryAfterSeconds = response.RetryAfterSeconds
        }
    };

    /// <summary>Version 1 keeps its original members and fixed waits.</summary>
    public IResult ToResult(bool isVersionTwo)
    {
        var extensions = new Dictionary<string, object?> { ["code"] = Code };
        if (isVersionTwo)
        {
            AddVersionTwo(extensions);
        }

        var problem = Results.Problem(statusCode: Status, title: Title, extensions: extensions);
        var wait = isVersionTwo ? RetryAfterSeconds : Code switch
        {
            "conversation.busy" => BusyRetrySeconds,
            "conversation.rate_limited" => RateLimitRetrySeconds,
            _ => null
        };
        return wait is { } seconds ? new RetryAfterResult(problem, seconds) : problem;
    }

    public Dictionary<string, object?> ToFrame(int sequence)
    {
        var frame = new Dictionary<string, object?>
        {
            ["sequence"] = sequence,
            ["type"] = Code,
            ["title"] = Title,
            ["status"] = Status,
            ["code"] = Code
        };
        AddVersionTwo(frame);
        return frame;
    }

    private void AddVersionTwo(Dictionary<string, object?> members)
    {
        if (Category is { } category)
        {
            members["failureCategory"] = category.ToWireValue();
        }

        if (RetryAfterSeconds is { } seconds)
        {
            members["retryAfterSeconds"] = seconds;
        }
    }

    private sealed class RetryAfterResult(IResult inner, int seconds) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.Headers.RetryAfter =
                seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return inner.ExecuteAsync(httpContext);
        }
    }
}
