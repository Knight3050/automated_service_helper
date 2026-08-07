using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class PropertyEvidenceMatcherTests
{
    private static readonly ProductPropertySelection[] Selections =
    [
        new("color", "颜色分类", "vlog", "Vlog套装"),
        new("plan", "套餐", "care-2", "随心换2年版")
    ];

    [Theory]
    [InlineData("Vlog套装 随心换2年版")]
    [InlineData("Vlog套装 / 随心换2年版")]
    [InlineData("颜色分类：Vlog套装\n套餐：随心换2年版")]
    public void MatchesInOrder_EquivalentScopedEvidence_ReturnsTrue(string evidence)
    {
        Assert.True(PropertyEvidenceMatcher.MatchesInOrder(evidence, Selections));
    }

    [Theory]
    [InlineData("Vlog套装")]
    [InlineData("随心换2年版 / Vlog套装")]
    [InlineData("Vlog套装Pro / 随心换2年版")]
    public void MatchesInOrder_IncompleteReversedOrConflictingEvidence_ReturnsFalse(string evidence)
    {
        Assert.False(PropertyEvidenceMatcher.MatchesInOrder(evidence, Selections));
    }
}
