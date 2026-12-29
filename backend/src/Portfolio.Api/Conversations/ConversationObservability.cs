using System.Diagnostics;
using System.Diagnostics.Metrics;
using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;

namespace Portfolio.Api.Conversations;

/// <summary>Redacted conversation metrics: outcome, locale, stage, duration and aggregate token counts only.</summary>
public static class ConversationObservability
{
    public const string MeterName = "Portfolio.Conversations";

    private static readonly Meter Meter = new(MeterName);
    private static readonly Counter<long> Requests = Meter.CreateCounter<long>("portfolio.conversation.requests");
    private static readonly Histogram<double> Duration =
        Meter.CreateHistogram<double>("portfolio.conversation.duration", "ms");
    private static readonly Histogram<double> StageDuration =
        Meter.CreateHistogram<double>("portfolio.conversation.stage.duration", "ms");
    private static readonly Counter<long> Tokens = Meter.CreateCounter<long>("portfolio.conversation.tokens");

    public static void Record(AssistantOutcome outcome, string locale, TimeSpan elapsed)
    {
        var tags = new TagList
        {
            { "outcome", outcome.ToWireValue() },
            { "locale", locale is "en" or "es" ? locale : "other" }
        };
        Requests.Add(1, tags);
        Duration.Record(elapsed.TotalMilliseconds, tags);
    }

    public static void RecordRejection(string reason) =>
        Requests.Add(1, new TagList { { "outcome", reason } });

    public static void RecordStage(ConversationStage stage, TimeSpan elapsed) =>
        StageDuration.Record(elapsed.TotalMilliseconds, new TagList { { "stage", stage.ToWireValue() } });

    public static void RecordTokens(AiUsage usage)
    {
        Tokens.Add(usage.InputTokens, new TagList { { "direction", "input" } });
        Tokens.Add(usage.OutputTokens, new TagList { { "direction", "output" } });
    }
}

public sealed class ConversationMetrics : IConversationMetrics
{
    public void StageCompleted(ConversationStage stage, TimeSpan elapsed) =>
        ConversationObservability.RecordStage(stage, elapsed);

    public void TokensUsed(AiUsage usage) => ConversationObservability.RecordTokens(usage);
}
