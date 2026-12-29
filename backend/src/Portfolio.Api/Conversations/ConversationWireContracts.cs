using System.Text.Json.Serialization;
using Microsoft.Extensions.Primitives;
using Portfolio.Application.Conversations;

namespace Portfolio.Api.Conversations;

public static class ConversationContractVersion
{
    public const string Header = "X-Portfolio-Conversation-Version";
    public const int Current = 2;

    /// <summary>An absent header selects the unchanged version 1; any value other than 2 is rejected.</summary>
    public static bool TryRead(StringValues header, out bool isVersionTwo)
    {
        isVersionTwo = header.Count == 1 && header[0] == "2";
        return header.Count == 0 || isVersionTwo;
    }
}

internal static class ConversationWire
{
    public static string ToWireValue(this ConversationStage stage) => stage switch
    {
        ConversationStage.Retrieving => "retrieving",
        ConversationStage.Generating => "generating",
        ConversationStage.Validating => "validating",
        _ => throw new ArgumentOutOfRangeException(nameof(stage))
    };

    public static string ToWireValue(this ConversationFailureCategory category) => category switch
    {
        ConversationFailureCategory.RateLimited => "rateLimited",
        ConversationFailureCategory.Unavailable => "unavailable",
        ConversationFailureCategory.Timeout => "timeout",
        ConversationFailureCategory.Configuration => "configuration",
        ConversationFailureCategory.InvalidRequest => "invalidRequest",
        _ => throw new ArgumentOutOfRangeException(nameof(category))
    };

    public static object VersionOne(ConversationResponse response) => new
    {
        conversationId = response.ConversationId,
        requestId = response.RequestId,
        outcome = response.Outcome.ToWireValue(),
        answer = response.Answer,
        sources = Sources(response),
        events = Events(response)
    };

    public static VersionTwoResponse VersionTwo(ConversationResponse response) => new(
        response.ConversationId, response.RequestId, response.Outcome.ToWireValue(), response.Answer,
        Sources(response), Events(response))
    {
        SourceGroups = response.SourceGroups.Count == 0 ? null : response.SourceGroups.Select(group =>
            new SourceGroupBody(group.DocumentId, group.RevisionId, group.Title, group.Locale, group.PassageIds)
            { Url = group.Url }).ToArray(),
        Presentations = response.Presentations.Count == 0 ? null : response.Presentations.Select(view =>
            new PresentationBody(PresentationView.Version, view.Kind, view.Payload)).ToArray(),
        Clarification = response.Clarification switch
        {
            null => null,
            ConversationClarification.Subject => "subject",
            _ => throw new ArgumentOutOfRangeException(nameof(response))
        }
    };

    private static SourceBody[] Sources(ConversationResponse response) =>
        [.. response.Sources.Select(source => new SourceBody(source.Id, source.Title, source.Locale, source.Url))];

    private static EventBody[] Events(ConversationResponse response) =>
        [.. response.Events.Select(item => new EventBody(item.Type, item.Status))];
}

internal sealed record SourceBody(Guid Id, string Title, string Locale, string? Url);

internal sealed record EventBody(string Type, string Status);

internal sealed record SourceGroupBody(
    Guid DocumentId, Guid RevisionId, string Title, string Locale, IReadOnlyList<Guid> PassageIds)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Url { get; init; }
}

internal sealed record PresentationBody(int Version, string Kind, object Data);

internal sealed record VersionTwoResponse(
    Guid? ConversationId, Guid RequestId, string Outcome, string? Answer,
    IReadOnlyList<SourceBody> Sources, IReadOnlyList<EventBody> Events)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceGroupBody>? SourceGroups { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<PresentationBody>? Presentations { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Clarification { get; init; }
}
