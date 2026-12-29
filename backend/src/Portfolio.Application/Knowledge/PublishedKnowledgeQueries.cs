using System.Text;
using Portfolio.Domain.Knowledge;

namespace Portfolio.Application.Knowledge;

public sealed record PublishedKnowledgeItem(
    Guid Id, Guid DocumentId, Guid RevisionId, string Title, string Locale, string Text);

public static class PublishedKnowledgeLimits
{
    public const int MaximumQueryLength = 1000;
    public const int DefaultResultLimit = 5;
    public const int MaximumResultLimit = 10;
    public const int MaximumContextCharacters = 16000;
}

public sealed class PublishedKnowledgeQueries(IPublishedKnowledgeReader reader)
{
    public async Task<IReadOnlyList<PublishedKnowledgeItem>> SearchAsync(
        string query,
        string locale,
        CancellationToken cancellationToken,
        int limit = PublishedKnowledgeLimits.DefaultResultLimit)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateLocale(locale);
        if (limit is < 1 or > PublishedKnowledgeLimits.MaximumResultLimit)
        {
            throw new ArgumentOutOfRangeException(nameof(limit));
        }

        var normalizedQuery = NormalizeQuery(query);
        var passages = await reader.SearchAsync(normalizedQuery, locale, limit, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var items = new List<PublishedKnowledgeItem>(Math.Min(passages.Count, limit));
        var seenIds = new HashSet<Guid>();
        var remainingCharacters = PublishedKnowledgeLimits.MaximumContextCharacters;
        foreach (var passage in passages.Take(limit))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = MapPublishedItem(passage);
            EnsureLocale(item, locale);
            if (!seenIds.Add(item.Id))
            {
                throw new InvalidDataException("Published knowledge reader returned a duplicate passage.");
            }

            if (item.Text.Length > remainingCharacters)
            {
                continue;
            }

            items.Add(item);
            remainingCharacters -= item.Text.Length;
        }

        return items.AsReadOnly();
    }

    public async Task<PublishedKnowledgeItem?> FetchAsync(Guid chunkId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (chunkId == Guid.Empty)
        {
            return null;
        }

        var passage = await reader.FetchAsync(chunkId, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return passage is null ? null : MapPublishedItem(passage);
    }

    private static string NormalizeQuery(string query)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length > PublishedKnowledgeLimits.MaximumQueryLength)
        {
            throw new ArgumentException("Invalid or oversized knowledge query.", nameof(query));
        }

        var normalized = query.Normalize(NormalizationForm.FormKC);
        var builder = new StringBuilder(normalized.Length);
        var pendingWhitespace = false;
        foreach (var character in normalized)
        {
            if (char.IsWhiteSpace(character))
            {
                pendingWhitespace = builder.Length > 0;
                continue;
            }

            if (pendingWhitespace)
            {
                builder.Append(' ');
                pendingWhitespace = false;
            }

            builder.Append(character);
        }

        if (builder.Length == 0 || builder.Length > PublishedKnowledgeLimits.MaximumQueryLength)
        {
            throw new ArgumentException("Invalid or oversized knowledge query.", nameof(query));
        }

        return builder.ToString();
    }

    /// <summary>Applies the same provenance and locale checks to items returned by any published reader.</summary>
    public static void EnsureValid(PublishedKnowledgeItem item, string locale)
    {
        EnsureValid(item);
        EnsureLocale(item, locale);
    }

    private static PublishedKnowledgeItem MapPublishedItem(PublishedPassage passage)
    {
        var item = new PublishedKnowledgeItem(passage.Id, passage.DocumentId, passage.RevisionId,
            passage.Title, passage.Locale, passage.Text);
        EnsureValid(item);
        return item;
    }

    private static void EnsureValid(PublishedKnowledgeItem item)
    {
        if (item.Id == Guid.Empty || item.DocumentId == Guid.Empty || item.RevisionId == Guid.Empty ||
            string.IsNullOrWhiteSpace(item.Title) || item.Title.Length > 200 ||
            item.Locale is not ("es" or "en") || string.IsNullOrWhiteSpace(item.Text) ||
            item.Text.Length > KnowledgeChunk.MaximumPassageLength)
        {
            throw new InvalidDataException("Published knowledge reader returned an invalid passage.");
        }
    }

    private static void EnsureLocale(PublishedKnowledgeItem item, string locale)
    {
        if (!string.Equals(item.Locale, locale, StringComparison.Ordinal))
        {
            throw new InvalidDataException("Published knowledge reader returned a mismatched locale.");
        }
    }

    private static void ValidateLocale(string locale)
    {
        if (locale is not ("es" or "en"))
        {
            throw new ArgumentException("Unsupported knowledge locale.", nameof(locale));
        }
    }
}
