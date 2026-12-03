using Npgsql;
using Portfolio.Application.Knowledge;

namespace Portfolio.Infrastructure.Knowledge;

// Supply a dedicated read-only data source with access to the published view.
public sealed class PostgresPublishedKnowledgeReader(NpgsqlDataSource dataSource) : IPublishedKnowledgeReader
{
    public async Task<PublishedPassage?> FetchAsync(Guid chunkId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var command = dataSource.CreateCommand("""
            SELECT id, document_id, revision_id, title, locale, ordinal, passage, approved_at
            FROM knowledge.published_chunks WHERE id = @id
            """);
        command.Parameters.AddWithValue("id", chunkId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new PublishedPassage(reader.GetGuid(0), reader.GetGuid(1), reader.GetGuid(2),
            reader.GetString(3), reader.GetString(4), reader.GetInt32(5), reader.GetString(6),
            reader.GetDateTime(7));
    }
}
