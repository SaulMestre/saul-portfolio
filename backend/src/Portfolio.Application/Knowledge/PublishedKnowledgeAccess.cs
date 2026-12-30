using Portfolio.Application.Conversations;
using Portfolio.Application.Projects;

namespace Portfolio.Application.Knowledge;

public sealed record KnowledgePassage(
    Guid PassageId, Guid DocumentId, Guid RevisionId, string Title, string Locale, string Excerpt);

public sealed record KnowledgeSearchResult(string State, string Locale, IReadOnlyList<KnowledgePassage> Passages);

public sealed record KnowledgeFetchResult(string State, string Locale, KnowledgePassage? Passage);

public static class KnowledgeAccessState
{
    public const string Supported = "supported";
    public const string Empty = "empty";
    public const string NotFound = "not_found";
    public const string Unavailable = "unavailable";
}

/// <summary>
/// Stateless read access to published knowledge for external hosts. It shares retrieval with the web assistant but
/// never uses its sessions or a language model.
/// </summary>
public sealed class PublishedKnowledgeAccess(
    ProjectQueries projects,
    IEvidenceRetriever? retriever,
    PublishedKnowledgeQueries? queries,
    IConversationFailureDiagnostics? diagnostics = null)
{
    // Leaves room for lexical results inside the short budget that external hosts receive.
    private static readonly TimeSpan EmbeddingBudget = TimeSpan.FromSeconds(3);

    /// <summary>Returns null when a project identifier is not published in the catalog.</summary>
    public async Task<KnowledgeSearchResult?> SearchAsync(
        string query, string locale, IReadOnlyList<string> projectIds, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> distinctIds = projectIds.Distinct(StringComparer.Ordinal).ToArray();
        PublicProjectDetail?[] subjects = [];
        try
        {
            if (distinctIds.Count > 0)
            {
                var catalog = await projects.SnapshotAsync(locale, cancellationToken);
                subjects = distinctIds.Select(id =>
                    catalog.FirstOrDefault(item => item.Detail.Id == id)?.Detail).ToArray();
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ReportFailure(exception);
            return new KnowledgeSearchResult(KnowledgeAccessState.Unavailable, locale, []);
        }

        if (subjects.Any(project => project is null))
        {
            return null;
        }

        if (retriever is null)
        {
            return new KnowledgeSearchResult(KnowledgeAccessState.Unavailable, locale, []);
        }

        var focus = subjects.Select(project => new KnowledgeSubject(Guid.Empty, project!.Title)).ToArray();
        var limit = focus.Length == 0
            ? PublishedKnowledgeLimits.DefaultResultLimit
            : PublishedKnowledgeLimits.MaximumResultLimit;
        try
        {
            var items = await retriever.RetrieveAsync(
                new ContextualQuery(query, locale, focus) { EmbeddingBudget = EmbeddingBudget }, limit, cancellationToken);
            var passages = items
                .OrderByDescending(item => focus.Any(subject => ConversationQuestion.IsSameSubject(
                    subject, ConversationFocusResolver.SubjectOf(item))))
                .Take(PublishedKnowledgeLimits.DefaultResultLimit).Select(ToPassage).ToArray();
            return new KnowledgeSearchResult(
                passages.Length == 0 ? KnowledgeAccessState.Empty : KnowledgeAccessState.Supported, locale, passages);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ReportFailure(exception);
            return new KnowledgeSearchResult(KnowledgeAccessState.Unavailable, locale, []);
        }
    }

    /// <summary>Reads the current publication again; withdrawn and other-locale passages are indistinguishable from unknown ones.</summary>
    public async Task<KnowledgeFetchResult> FetchAsync(Guid passageId, string locale, CancellationToken cancellationToken)
    {
        if (queries is null)
        {
            return new KnowledgeFetchResult(KnowledgeAccessState.Unavailable, locale, null);
        }

        try
        {
            var item = await queries.FetchAsync(passageId, cancellationToken);
            return item is not null && string.Equals(item.Locale, locale, StringComparison.Ordinal)
                ? new KnowledgeFetchResult(KnowledgeAccessState.Supported, locale, ToPassage(item))
                : new KnowledgeFetchResult(KnowledgeAccessState.NotFound, locale, null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ReportFailure(exception);
            return new KnowledgeFetchResult(KnowledgeAccessState.Unavailable, locale, null);
        }
    }

    private void ReportFailure(Exception exception)
    {
        if (exception is EvidenceRetrievalException retrieval)
        {
            diagnostics?.RetrievalFailed(retrieval.Stage, retrieval.InnerException!);
            return;
        }

        diagnostics?.RetrievalFailed(ConversationFailureStage.Retrieval, exception);
    }

    private static KnowledgePassage ToPassage(PublishedKnowledgeItem item) =>
        new(item.Id, item.DocumentId, item.RevisionId, item.Title, item.Locale, item.Text);
}
