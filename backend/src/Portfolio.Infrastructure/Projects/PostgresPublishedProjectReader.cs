using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pgvector.EntityFrameworkCore;
using Portfolio.Application.Projects;
using Portfolio.Domain.Knowledge;
using Portfolio.Infrastructure.Knowledge.Persistence;

namespace Portfolio.Infrastructure.Projects;

public sealed class PostgresPublishedProjectReader(NpgsqlDataSource dataSource) : IPublishedProjectReader
{
    public async Task<IReadOnlyList<PublishedProject>> ListAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = new DbContextOptionsBuilder<PortfolioDbContext>()
            .UseNpgsql(dataSource, options => options.UseVector())
            .Options;
        await using var context = new PortfolioDbContext(options);
        var rows = await context.Database.SqlQuery<PublishedProjectRow>($"""
            SELECT source_document_id AS "SourceDocumentId",
                   metadata AS "Metadata"
            FROM knowledge.published_projects
            ORDER BY project_id
            LIMIT 51
            """).ToListAsync(cancellationToken);
        return rows.Select(row => new PublishedProject(
            Deserialize(row.Metadata),
            row.SourceDocumentId)).ToArray();
    }

    private static ProjectMetadata Deserialize(string json)
    {
        try
        {
            var metadata = JsonSerializer.Deserialize<ProjectMetadata>(json, JsonSerializerOptions.Web)
                ?? throw new JsonException("Project metadata is null.");
            return new ProjectMetadata(
                metadata.Id,
                metadata.English,
                metadata.Spanish,
                metadata.Technologies,
                metadata.Href);
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            throw new InvalidOperationException("Published project metadata is invalid.", exception);
        }
    }

    private sealed class PublishedProjectRow
    {
        public Guid SourceDocumentId { get; init; }
        public string Metadata { get; init; } = "";
    }
}
