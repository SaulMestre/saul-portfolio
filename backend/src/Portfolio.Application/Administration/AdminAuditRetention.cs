namespace Portfolio.Application.Administration;

public interface IAdminAuditRetentionStore
{
    Task<int> PruneBatchAsync(CancellationToken cancellationToken);
}

public sealed class AdminAuditRetention(IAdminAuditRetentionStore store)
{
    public const int BatchSize = 500;
    public const int MaximumBatches = 10;

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var total = 0;
        for (var batch = 0; batch < MaximumBatches; batch++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var removed = await store.PruneBatchAsync(cancellationToken);
            total += removed;
            if (removed < BatchSize)
            {
                break;
            }
        }

        return total;
    }
}
