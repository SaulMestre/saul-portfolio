namespace Portfolio.Domain.Knowledge;

// Offsets use UTF-16 code units, matching the original .NET string.
public sealed record KnowledgeChunk(Guid Id, int Ordinal, int StartOffset, int EndOffset, string Passage)
{
    public const int MaximumChunks = 1024;
    public const int MaximumPassageLength = 8000;

    public static void ValidateIndex(
        string content,
        IReadOnlyList<KnowledgeChunk> chunks,
        int contentStartOffset = 0)
    {
        if (contentStartOffset < 0 || contentStartOffset > content.Length ||
            chunks.Count is < 1 or > MaximumChunks)
        {
            throw new ArgumentException("Invalid knowledge chunk count.", nameof(chunks));
        }

        var coveredUntil = contentStartOffset;
        var ids = new HashSet<Guid>();
        for (var index = 0; index < chunks.Count; index++)
        {
            var chunk = chunks[index];
            if (chunk.Id == Guid.Empty || !ids.Add(chunk.Id) || chunk.Ordinal != index ||
                chunk.StartOffset < 0 || chunk.EndOffset <= chunk.StartOffset ||
                chunk.EndOffset > content.Length ||
                chunk.EndOffset - chunk.StartOffset > MaximumPassageLength ||
                string.IsNullOrWhiteSpace(chunk.Passage) ||
                !content.AsSpan(chunk.StartOffset, chunk.EndOffset - chunk.StartOffset)
                    .SequenceEqual(chunk.Passage.AsSpan()) ||
                SplitsSurrogate(content, chunk.StartOffset) || SplitsSurrogate(content, chunk.EndOffset) ||
                chunk.EndOffset <= coveredUntil ||
                (chunk.StartOffset > coveredUntil &&
                    !string.IsNullOrWhiteSpace(content[coveredUntil..chunk.StartOffset])))
            {
                throw new ArgumentException("Invalid or incomplete knowledge index.", nameof(chunks));
            }

            coveredUntil = chunk.EndOffset;
        }

        if (!string.IsNullOrWhiteSpace(content[coveredUntil..]))
        {
            throw new ArgumentException("Knowledge index does not cover the document.", nameof(chunks));
        }
    }

    private static bool SplitsSurrogate(string content, int offset) =>
        offset > 0 && offset < content.Length &&
        char.IsHighSurrogate(content[offset - 1]) && char.IsLowSurrogate(content[offset]);
}
