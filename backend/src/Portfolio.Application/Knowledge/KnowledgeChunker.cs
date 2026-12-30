using System.Buffers.Binary;
using System.Security.Cryptography;
using Portfolio.Domain.Knowledge;

namespace Portfolio.Application.Knowledge;

public static class KnowledgeChunker
{
    // Character budget is provisional; enforce the selected tokenizer's limit before embedding.
    public const int TargetLength = 1600;
    public const int HardSplitOverlap = 128;
    private const int EarliestPreferredBoundary = TargetLength / 2;
    private const int AlgorithmVersion = 1;

    public static IReadOnlyList<KnowledgeChunk> Split(KnowledgeRevision revision, CancellationToken cancellationToken)
    {
        var content = revision.Content;
        var chunks = new List<KnowledgeChunk>();
        var start = revision.ContentStartOffset;
        while (start < content.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            while (start < content.Length && char.IsWhiteSpace(content[start]))
            {
                start++;
            }

            if (start == content.Length)
            {
                break;
            }

            var (end, hardSplit) = FindEnd(content, start);
            var ordinal = chunks.Count;
            chunks.Add(new KnowledgeChunk(CreateId(revision.Id, ordinal, start, end),
                ordinal, start, end, content[start..end]));
            start = hardSplit ? SafeBoundary(content, end - HardSplitOverlap) : end;
        }

        KnowledgeChunk.ValidateIndex(content, chunks, revision.ContentStartOffset);
        return chunks.AsReadOnly();
    }

    private static (int End, bool HardSplit) FindEnd(string content, int start)
    {
        var limit = Math.Min(content.Length, start + TargetLength);
        if (limit == content.Length)
        {
            return (limit, false);
        }

        var earliest = start + EarliestPreferredBoundary;
        for (var index = limit; index >= earliest; index--)
        {
            if (content[index - 1] == '\n' && content[index] is '\n' or '#')
            {
                return (index, false);
            }
        }

        for (var index = limit; index >= earliest; index--)
        {
            if (char.IsWhiteSpace(content[index - 1]))
            {
                return (index, false);
            }
        }

        return (SafeBoundary(content, limit), true);
    }

    private static int SafeBoundary(string content, int offset) =>
        offset > 0 && offset < content.Length &&
        char.IsHighSurrogate(content[offset - 1]) && char.IsLowSurrogate(content[offset])
            ? offset - 1
            : offset;

    private static Guid CreateId(Guid revisionId, int ordinal, int start, int end)
    {
        Span<byte> identity = stackalloc byte[32];
        revisionId.TryWriteBytes(identity);
        BinaryPrimitives.WriteInt32LittleEndian(identity[16..], AlgorithmVersion);
        BinaryPrimitives.WriteInt32LittleEndian(identity[20..], ordinal);
        BinaryPrimitives.WriteInt32LittleEndian(identity[24..], start);
        BinaryPrimitives.WriteInt32LittleEndian(identity[28..], end);
        Span<byte> digest = stackalloc byte[32];
        SHA256.HashData(identity, digest);
        return new Guid(digest[..16]);
    }
}
