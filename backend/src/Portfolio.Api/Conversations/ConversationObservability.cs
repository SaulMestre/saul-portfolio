using System.Diagnostics;
using System.Diagnostics.Metrics;
using Portfolio.Application.Conversations;

namespace Portfolio.Api.Conversations;

/// <summary>Redacted conversation metrics: outcome, locale and duration only.</summary>
public static class ConversationObservability
{
    public const string MeterName = "Portfolio.Conversations";

    private static readonly Meter Meter = new(MeterName);
    private static readonly Counter<long> Requests = Meter.CreateCounter<long>("portfolio.conversation.requests");
    private static readonly Histogram<double> Duration =
        Meter.CreateHistogram<double>("portfolio.conversation.duration", "ms");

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
}
