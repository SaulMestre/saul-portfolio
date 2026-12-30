using System.Text;
using Portfolio.Domain.Knowledge;

namespace Portfolio.Application.Knowledge;

public sealed record KnowledgeImportRequest(Guid DocumentId, Guid RevisionId, string Title,
    string Locale, string SourceReference, string FileName);

public static class KnowledgeDocumentImport
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static async Task<KnowledgeRevision> ReadAsync(KnowledgeImportRequest request,
        Stream input, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var extension = Path.GetExtension(request.FileName);
        if (!string.Equals(extension, ".md", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(extension, ".txt", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Only Markdown and plain-text documents are supported.", nameof(request));
        }

        using var buffer = new MemoryStream();
        var block = new byte[8192];
        while (true)
        {
            var remaining = KnowledgeRevision.MaximumContentBytes + 1 - (int)buffer.Length;
            var count = await input.ReadAsync(block.AsMemory(0, Math.Min(block.Length, remaining)), cancellationToken);
            if (count == 0)
            {
                break;
            }

            buffer.Write(block, 0, count);
            if (buffer.Length > KnowledgeRevision.MaximumContentBytes)
            {
                throw new ArgumentException("Knowledge document exceeds the UTF-8 byte limit.", nameof(input));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        var text = StrictUtf8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
        if (text.StartsWith('\uFEFF'))
        {
            text = text[1..];
        }

        text = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var frontmatter = string.Equals(extension, ".md", StringComparison.OrdinalIgnoreCase)
            ? ProjectFrontmatter.Parse(text)
            : ProjectFrontmatterResult.None;
        return new KnowledgeRevision(request.DocumentId, request.RevisionId, request.Title,
            request.Locale, request.SourceReference, text, frontmatter.Project, frontmatter.ContentStartOffset);
    }
}
