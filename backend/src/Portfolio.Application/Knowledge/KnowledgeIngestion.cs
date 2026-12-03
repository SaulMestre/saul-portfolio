namespace Portfolio.Application.Knowledge;

// Internal operator use cases; deliberately not registered in the public API.
public sealed class KnowledgeIngestion(IKnowledgeDocumentStore store)
{
    public async Task<int> ImportAsync(KnowledgeImportRequest request, Stream input,
        CancellationToken cancellationToken)
    {
        var revision = await KnowledgeDocumentImport.ReadAsync(request, input, cancellationToken);
        return await store.AppendDraftAsync(revision, cancellationToken);
    }

    public async Task<bool> IndexAsync(Guid revisionId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var revision = await store.GetApprovedUnindexedRevisionAsync(revisionId, cancellationToken);
        if (revision is null)
        {
            return false;
        }

        var chunks = KnowledgeChunker.Split(revision, cancellationToken);
        return await store.StoreIndexAsync(revision.Id, chunks, cancellationToken);
    }
}
