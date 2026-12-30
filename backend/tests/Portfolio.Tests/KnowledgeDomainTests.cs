using Portfolio.Domain.Knowledge;
using Xunit;

namespace Portfolio.Tests;

public sealed class KnowledgeDomainTests
{
    [Fact]
    public void RevisionValidatesInputAndComputesStableHash()
    {
        var document = Guid.NewGuid();
        var revision = new KnowledgeRevision(document, Guid.NewGuid(), "Title", "es", "fixture", "abc");
        Assert.Equal(document, revision.DocumentId);
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", revision.ContentHash);
        Assert.Throws<ArgumentException>(() => new KnowledgeRevision(Guid.Empty, Guid.NewGuid(), "Title", "es", "fixture", "abc"));
        Assert.Throws<ArgumentException>(() => new KnowledgeRevision(document, Guid.Empty, "Title", "es", "fixture", "abc"));
        Assert.Throws<ArgumentException>(() => new KnowledgeRevision(document, Guid.NewGuid(), "", "es", "fixture", "abc"));
        Assert.Throws<ArgumentException>(() => new KnowledgeRevision(document, Guid.NewGuid(), "Title", "fr", "fixture", "abc"));
        Assert.Throws<ArgumentException>(() => new KnowledgeRevision(document, Guid.NewGuid(), "Title", "en", "", "abc"));
        Assert.Throws<ArgumentException>(() => new KnowledgeRevision(document, Guid.NewGuid(), "Title", "en", "fixture", " "));
        Assert.Throws<ArgumentException>(() => new KnowledgeRevision(document, Guid.NewGuid(), "Title", "en", "fixture", "a\0b"));
        Assert.Throws<ArgumentException>(() => new KnowledgeRevision(document, Guid.NewGuid(), "Title", "en", "fixture", "\uD800"));
        Assert.Throws<ArgumentException>(() => new KnowledgeRevision(document, Guid.NewGuid(), "Title", "en", "fixture", new string('é', 131073)));
        Assert.Throws<ArgumentException>(() => new KnowledgeRevision(document, Guid.NewGuid(), new string('x', 201), "en", "fixture", "abc"));
    }

    [Fact]
    public void IndexRequiresExactCompletePassages()
    {
        const string content = "abc def";
        var first = new KnowledgeChunk(Guid.NewGuid(), 0, 0, 3, "abc");
        var second = new KnowledgeChunk(Guid.NewGuid(), 1, 4, 7, "def");
        KnowledgeChunk.ValidateIndex(content, [first, second]);
        KnowledgeChunk.ValidateIndex(content, [first, second with { StartOffset = 2, Passage = "c def" }]);
        Assert.Throws<ArgumentException>(() => KnowledgeChunk.ValidateIndex(content, []));
        Assert.Throws<ArgumentException>(() => KnowledgeChunk.ValidateIndex(content, [first]));
        Assert.Throws<ArgumentException>(() => KnowledgeChunk.ValidateIndex(content, [first, second with { Id = first.Id }]));
        Assert.Throws<ArgumentException>(() => KnowledgeChunk.ValidateIndex(content, [first, second with { Ordinal = 2 }]));
        Assert.Throws<ArgumentException>(() => KnowledgeChunk.ValidateIndex(content, [first, second with { Passage = "xyz" }]));
        Assert.Throws<ArgumentException>(() => KnowledgeChunk.ValidateIndex(content, [first, second with { StartOffset = 5, Passage = "ef" }]));
        Assert.Throws<ArgumentException>(() => KnowledgeChunk.ValidateIndex(content, [first with { EndOffset = 8 }]));
        Assert.Throws<ArgumentException>(() => KnowledgeChunk.ValidateIndex("😀", [new(Guid.NewGuid(), 0, 0, 1, "\uD83D")]));
    }

    [Fact]
    public void IndexValidationCanStartAtTheKnowledgeBody()
    {
        const string content = "---\nmetadata\n---\nbody";
        var chunk = new KnowledgeChunk(Guid.NewGuid(), 0, 17, content.Length, "body");

        KnowledgeChunk.ValidateIndex(content, [chunk], 17);

        Assert.Throws<ArgumentException>(() => KnowledgeChunk.ValidateIndex(content, [chunk], 0));
        Assert.Throws<ArgumentException>(() =>
            KnowledgeChunk.ValidateIndex(content, [chunk], content.Length + 1));
    }
}
