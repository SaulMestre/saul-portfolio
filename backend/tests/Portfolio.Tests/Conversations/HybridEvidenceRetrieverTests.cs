using Portfolio.Application.Conversations;
using Portfolio.Application.Knowledge;
using Xunit;

namespace Portfolio.Tests.Conversations;

public sealed class HybridEvidenceRetrieverTests
{
    [Fact]
    public void FusionPrioritizesAgreementAndDeduplicatesWithinLimits()
    {
        var first = new PublishedKnowledgeItem(Guid.NewGuid(), "First", "en", "one");
        var shared = new PublishedKnowledgeItem(Guid.NewGuid(), "Shared", "en", "two");
        var semantic = new PublishedKnowledgeItem(Guid.NewGuid(), "Semantic", "en", "three");
        var result = HybridEvidenceRetriever.Fuse([first, shared], [semantic, shared], 2);

        Assert.Equal(shared, result[0]);
        Assert.Equal(2, result.Count);
        Assert.Equal(2, result.Select(item => item.Id).Distinct().Count());
    }
}
