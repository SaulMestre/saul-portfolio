using System.Text;
using Portfolio.Application.Knowledge;
using Portfolio.Domain.Knowledge;
using Xunit;

namespace Portfolio.Tests;

public sealed class KnowledgeIngestionTests
{
    private static KnowledgeImportRequest Request(string filename = "sample.md") =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Synthetic title", "es", "operator-source", filename);

    private static MemoryStream Bytes(string text) => new(Encoding.UTF8.GetBytes(text));

    [Fact]
    public async Task ImportsStrictUtf8AndNormalizesLineEndingsBeforeHashing()
    {
        var request = Request("sample.MD");
        using var input = Bytes("\uFEFF# Arquitectura\r\n\r\nTexto\rfinal 😀");
        var revision = await KnowledgeDocumentImport.ReadAsync(request, input, CancellationToken.None);
        Assert.Equal("# Arquitectura\n\nTexto\nfinal 😀", revision.Content);
        Assert.Equal(request.DocumentId, revision.DocumentId);
        Assert.Equal(request.RevisionId, revision.Id);
        Assert.Equal(request.SourceReference, revision.SourceReference);
        Assert.Equal(request.Locale, revision.Locale);
        using var same = Bytes(revision.Content);
        var duplicate = await KnowledgeDocumentImport.ReadAsync(request with { FileName = "sample.txt" },
            same, CancellationToken.None);
        Assert.Equal(revision.ContentHash, duplicate.ContentHash);
    }

    [Fact]
    public async Task RejectsUnsupportedInvalidAndOversizedInput()
    {
        var token = CancellationToken.None;
        using var unsupported = Bytes("text");
        await Assert.ThrowsAsync<ArgumentException>(() =>
            KnowledgeDocumentImport.ReadAsync(Request("sample.pdf"), unsupported, token));
        using var malformed = new MemoryStream([0xff, 0xfe, 0x41]);
        await Assert.ThrowsAsync<DecoderFallbackException>(() =>
            KnowledgeDocumentImport.ReadAsync(Request(), malformed, token));
        using var empty = Bytes(" \n");
        await Assert.ThrowsAsync<ArgumentException>(() =>
            KnowledgeDocumentImport.ReadAsync(Request(), empty, token));
        using var large = Bytes(new string('x', KnowledgeRevision.MaximumContentBytes + 1));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            KnowledgeDocumentImport.ReadAsync(Request(), large, token));
        using var exact = Bytes(new string('x', KnowledgeRevision.MaximumContentBytes));
        var revision = await KnowledgeDocumentImport.ReadAsync(Request(), exact, token);
        Assert.Equal(KnowledgeRevision.MaximumContentBytes, revision.Content.Length);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            KnowledgeDocumentImport.ReadAsync(Request(), exact, canceled.Token));
    }

    [Fact]
    public void PrefersSectionBoundariesAndStableRevisionSpecificIds()
    {
        var content = new string('a', 1000) + "\n# Second\n" + new string('b', 1100);
        var revision = new KnowledgeRevision(Guid.NewGuid(), Guid.NewGuid(), "Title", "en", "source", content);
        var chunks = KnowledgeChunker.Split(revision, CancellationToken.None);
        Assert.Equal(2, chunks.Count);
        Assert.Equal(1001, chunks[0].EndOffset);
        Assert.StartsWith("# Second", chunks[1].Passage);
        Assert.Equal(chunks.ToArray(), KnowledgeChunker.Split(revision, CancellationToken.None).ToArray());
        var another = new KnowledgeRevision(revision.DocumentId, Guid.NewGuid(), "Title", "en", "source", content);
        Assert.NotEqual(chunks[0].Id, KnowledgeChunker.Split(another, CancellationToken.None)[0].Id);
    }

    [Fact]
    public void HardSplitsAreBoundedCompleteAndUnicodeSafe()
    {
        var content = " " + new string('x', 1598) + "😀" + new string('y', 5000) + "   ";
        var revision = new KnowledgeRevision(Guid.NewGuid(), Guid.NewGuid(), "Title", "es", "source", content);
        var chunks = KnowledgeChunker.Split(revision, CancellationToken.None);
        Assert.True(chunks.Count > 1);
        Assert.All(chunks, chunk => Assert.InRange(chunk.Passage.Length, 1, KnowledgeChunker.TargetLength));
        Assert.InRange(chunks[0].EndOffset - chunks[1].StartOffset, 1, KnowledgeChunker.HardSplitOverlap + 1);
        KnowledgeChunk.ValidateIndex(content, chunks);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => KnowledgeChunker.Split(revision, canceled.Token));
    }

    [Fact]
    public void HandlesParagraphWordAndWhitespaceBoundaries()
    {
        var content = new string('a', 1000) + "\n\n" + string.Concat(Enumerable.Repeat(" palabra", 400)) + new string(' ', 4000) + "final";
        var revision = new KnowledgeRevision(Guid.NewGuid(), Guid.NewGuid(), "Title", "es", "source", content);
        var chunks = KnowledgeChunker.Split(revision, CancellationToken.None);
        Assert.Equal(1001, chunks[0].EndOffset);
        Assert.Equal("final", chunks[^1].Passage);
        Assert.All(chunks, chunk => Assert.False(string.IsNullOrWhiteSpace(chunk.Passage)));
        KnowledgeChunk.ValidateIndex(content, chunks);
    }

    [Fact]
    public async Task ChunksOnlyTheKnowledgeBodyForProjectDocuments()
    {
        var content = ProjectDocument("""
            ---
            project:
              id: body-offset
              title:
                en: Body Offset
                es: Desplazamiento
              summary:
                en: Summary
                es: Resumen
              detail:
                en: Detail
                es: Detalle
              technologies:
                - .NET
            ---

            # Searchable body
            """);
        var request = new KnowledgeImportRequest(
            Guid.NewGuid(), Guid.NewGuid(), "Synthetic", "en", "synthetic", "project.md");
        using var input = Bytes(content);
        var revision = await KnowledgeDocumentImport.ReadAsync(request, input, CancellationToken.None);

        var chunks = KnowledgeChunker.Split(revision, CancellationToken.None);

        Assert.All(chunks, chunk => Assert.True(chunk.StartOffset >= revision.ContentStartOffset));
        Assert.DoesNotContain("project:", string.Concat(chunks.Select(chunk => chunk.Passage)));
        KnowledgeChunk.ValidateIndex(revision.Content, chunks, revision.ContentStartOffset);
    }

    private static string ProjectDocument(string value) => value.ReplaceLineEndings("\n");
}
