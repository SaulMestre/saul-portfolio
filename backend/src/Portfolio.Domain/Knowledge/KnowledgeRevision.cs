using System.Security.Cryptography;
using System.Text;

namespace Portfolio.Domain.Knowledge;

public sealed class KnowledgeRevision
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    public const int MaximumContentBytes = 262144;

    public KnowledgeRevision(Guid documentId, Guid id, string title, string locale,
        string sourceReference, string content)
    {
        if (documentId == Guid.Empty || id == Guid.Empty ||
            !IsValidText(title, 200) || locale is not ("es" or "en") ||
            !IsValidText(sourceReference, 2000) || !IsValidText(content, MaximumContentBytes))
        {
            throw new ArgumentException("Invalid knowledge revision.");
        }

        var bytes = StrictUtf8.GetBytes(content);
        if (bytes.Length > MaximumContentBytes)
        {
            throw new ArgumentException("Knowledge document exceeds the UTF-8 byte limit.", nameof(content));
        }

        DocumentId = documentId;
        Id = id;
        Title = title;
        Locale = locale;
        SourceReference = sourceReference;
        Content = content;
        ContentHash = Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    public Guid DocumentId { get; }
    public Guid Id { get; }
    public string Title { get; }
    public string Locale { get; }
    public string SourceReference { get; }
    public string Content { get; }
    public string ContentHash { get; }

    private static bool IsValidText(string value, int limit) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= limit &&
        !value.Contains('\0') && IsValidUtf8(value);

    private static bool IsValidUtf8(string value)
    {
        try
        {
            StrictUtf8.GetByteCount(value);
            return true;
        }
        catch (EncoderFallbackException)
        {
            return false;
        }
    }
}
