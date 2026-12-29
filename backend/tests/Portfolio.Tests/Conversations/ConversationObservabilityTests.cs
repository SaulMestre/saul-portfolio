using System.Diagnostics.Metrics;
using Portfolio.Api.Conversations;
using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;
using Xunit;

namespace Portfolio.Tests.Conversations;

public sealed class ConversationObservabilityTests
{
    [Fact]
    public void MetricsCarryOnlyAllowlistedTags()
    {
        var tags = new List<KeyValuePair<string, object?>>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == ConversationObservability.MeterName)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, _, measurementTags, _) => tags.AddRange(measurementTags.ToArray()));
        listener.SetMeasurementEventCallback<double>((_, _, measurementTags, _) => tags.AddRange(measurementTags.ToArray()));
        listener.Start();

        ConversationObservability.Record(AssistantOutcome.Supported, "es", TimeSpan.FromMilliseconds(12));
        ConversationObservability.Record(AssistantOutcome.Timeout, "attacker-controlled-locale", TimeSpan.Zero);

        var metrics = new ConversationMetrics();
        metrics.StageCompleted(ConversationStage.Generating, TimeSpan.FromMilliseconds(3));
        metrics.TokensUsed(new AiUsage(12, 4));

        Assert.All(tags, tag => Assert.Contains(tag.Key, new[] { "outcome", "locale", "stage", "direction" }));
        Assert.Contains(tags, tag => tag is { Key: "stage", Value: "generating" });
        Assert.Contains(tags, tag => tag is { Key: "direction", Value: "output" });
        Assert.Contains(tags, tag => tag is { Key: "locale", Value: "other" });
        Assert.DoesNotContain(tags, tag => tag.Value?.ToString()?.Contains("attacker", StringComparison.Ordinal) == true);
    }
}
