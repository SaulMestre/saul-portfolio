using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Portfolio.Application.Ai;
using Portfolio.Domain.Knowledge;

namespace Portfolio.Application.Knowledge;

public static class EmbeddingGenerationIdentity
{
    public static Guid For(EmbeddingModelDescriptor model) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(model)))[..16]);
}

public interface IKnowledgeEmbeddingStore
{
    Task<bool> StoreAsync(Guid revisionId, EmbeddingModelDescriptor model,
        IReadOnlyList<KnowledgeChunk> chunks, IReadOnlyList<EmbeddedVector> vectors, CancellationToken cancellationToken);
}

public interface IKnowledgeEmbeddingIndexer
{
    Task<bool> IndexAsync(KnowledgeRevision revision, CancellationToken cancellationToken);
}

public sealed class KnowledgeEmbeddingIndexer(EmbeddingGenerator generator, IKnowledgeEmbeddingStore store)
    : IKnowledgeEmbeddingIndexer
{
    public async Task<bool> IndexAsync(KnowledgeRevision revision, CancellationToken cancellationToken)
    {
        var chunks = KnowledgeChunker.Split(revision, cancellationToken);
        var result = await generator.EmbedAsync(chunks.Select(chunk => chunk.Passage).ToArray(),
            EmbeddingPurpose.Document, cancellationToken);
        return result.Succeeded && await store.StoreAsync(revision.Id, generator.Model, chunks, result.Vectors,
            cancellationToken);
    }
}

public interface ISemanticPublishedKnowledgeReader
{
    Task<IReadOnlyList<PublishedKnowledgeItem>> SearchAsync(EmbeddedVector query, string locale, int limit,
        CancellationToken cancellationToken);
}
