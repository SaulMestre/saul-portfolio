using Npgsql;
using Portfolio.Application.Administration;

namespace Portfolio.Infrastructure.Administration;

public sealed class PostgresAdminAuditRetentionStore(NpgsqlDataSource dataSource) : IAdminAuditRetentionStore
{
    public async Task<int> PruneBatchAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("SELECT administration.prune_audit_events()");
        return (int)(await command.ExecuteScalarAsync(cancellationToken)
            ?? throw new InvalidOperationException("Audit retention did not return a count."));
    }
}
