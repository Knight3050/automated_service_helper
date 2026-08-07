using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class OrderMatcherTests
{
    [Fact]
    public void Match_DynamicPropertiesCompleteOrderedEvidence_ReturnsUniqueMatch()
    {
        var task = CreateDynamicTask();
        var candidate = new PendingOrder("new-1", task.ProductId, null,
            "颜色分类：Vlog套装\n套餐：随心换2年版", 1, 299m, task.ScheduledAt.AddSeconds(1));

        var result = OrderMatcher.Match(OrderSnapshot.Empty, [candidate], task);

        Assert.Equal(OrderMatchKind.UniqueMatch, result.Kind);
    }

    [Fact]
    public void Match_DynamicPropertiesMissingOneOption_ReturnsAmbiguous()
    {
        var task = CreateDynamicTask();
        var candidate = new PendingOrder("new-1", task.ProductId, null,
            "Vlog套装", 1, 299m, task.ScheduledAt.AddSeconds(1));

        var result = OrderMatcher.Match(OrderSnapshot.Empty, [candidate], task);

        Assert.Equal(OrderMatchKind.Ambiguous, result.Kind);
    }

    [Fact]
    public void Match_DynamicPropertiesReversedOrder_ReturnsNoMatch()
    {
        var task = CreateDynamicTask();
        var candidate = new PendingOrder("new-1", task.ProductId, null,
            "随心换2年版 / Vlog套装", 1, 299m, task.ScheduledAt.AddSeconds(1));

        var result = OrderMatcher.Match(OrderSnapshot.Empty, [candidate], task);

        Assert.Equal(OrderMatchKind.NoMatch, result.Kind);
    }

    [Fact]
    public void Match_OldOrderAndOneNewExactOrder_ReturnsUniqueNewOrder()
    {
        var task = CreateTask();
        var old = Candidate("old-1", task.ScheduledAt.AddMinutes(-5));
        var added = Candidate("new-1", task.ScheduledAt.AddSeconds(1));
        var baseline = new OrderSnapshot(new HashSet<string>(StringComparer.Ordinal) { old.OrderId });

        var result = OrderMatcher.Match(baseline, [old, added], task);

        Assert.Equal(OrderMatchKind.UniqueMatch, result.Kind);
        Assert.Equal("new-1", result.Order!.OrderId);
    }

    [Fact]
    public void Match_TwoNewCandidates_ReturnsAmbiguous()
    {
        var task = CreateTask();

        var result = OrderMatcher.Match(
            OrderSnapshot.Empty,
            [Candidate("new-1", task.ScheduledAt), Candidate("new-2", task.ScheduledAt.AddSeconds(1))],
            task);

        Assert.Equal(OrderMatchKind.Ambiguous, result.Kind);
        Assert.Null(result.Order);
    }

    [Theory]
    [InlineData("different", "sku-red", "红色", 1, 299)]
    [InlineData("1046554919824", "sku-blue", "蓝色", 1, 299)]
    [InlineData("1046554919824", "sku-red", "红色", 2, 299)]
    [InlineData("1046554919824", "sku-red", "红色", 1, 300)]
    public void Match_MismatchedCandidate_ReturnsNoMatch(
        string productId,
        string skuId,
        string skuText,
        int quantity,
        decimal amount)
    {
        var task = CreateTask();
        var candidate = new PendingOrder(
            "new-1",
            productId,
            skuId,
            skuText,
            quantity,
            amount,
            task.ScheduledAt.AddSeconds(1));

        var result = OrderMatcher.Match(OrderSnapshot.Empty, [candidate], task);

        Assert.Equal(OrderMatchKind.NoMatch, result.Kind);
    }

    public static TheoryData<PendingOrder> IncompleteCandidates
    {
        get
        {
            var task = CreateTask();
            var complete = Candidate("new-1", task.ScheduledAt.AddSeconds(1));
            return new TheoryData<PendingOrder>
            {
                complete with { CreatedAt = null },
                complete with { SkuText = null },
                complete with { Quantity = null },
                complete with { Amount = null }
            };
        }
    }

    [Theory]
    [MemberData(nameof(IncompleteCandidates))]
    public void Match_NewCandidateWithIncompleteEvidence_ReturnsAmbiguous(PendingOrder candidate)
    {
        var result = OrderMatcher.Match(OrderSnapshot.Empty, [candidate], CreateTask());

        Assert.Equal(OrderMatchKind.Ambiguous, result.Kind);
        Assert.Null(result.Order);
    }

    [Fact]
    public void Match_CandidateCreatedBeforeScheduledTime_ReturnsNoMatch()
    {
        var task = CreateTask();

        var result = OrderMatcher.Match(
            OrderSnapshot.Empty,
            [Candidate("new-1", task.ScheduledAt.AddSeconds(-1))],
            task);

        Assert.Equal(OrderMatchKind.NoMatch, result.Kind);
    }

    [Fact]
    public void Match_ExactSkuTextWithoutInternalSkuId_ReturnsUniqueMatch()
    {
        var task = CreateTask();
        var candidate = Candidate("new-1", task.ScheduledAt.AddSeconds(1)) with { SkuId = null };

        var result = OrderMatcher.Match(OrderSnapshot.Empty, [candidate], task);

        Assert.Equal(OrderMatchKind.UniqueMatch, result.Kind);
    }

    private static PendingOrder Candidate(string orderId, DateTimeOffset createdAt) => new(
        orderId,
        "1046554919824",
        "sku-red",
        "红色",
        1,
        299m,
        createdAt);

    private static OrderTask CreateTask() => OrderTask.Create(
        "https://detail.tmall.com/item.htm?id=1046554919824",
        "1046554919824",
        "sku-red",
        "红色",
        1,
        299m,
        "上海市***路",
        new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.FromHours(8)));

    private static OrderTask CreateDynamicTask() => OrderTask.Create(
        "https://detail.tmall.com/item.htm?id=1046554919824",
        "1046554919824",
        [
            new ProductPropertySelection("color", "颜色分类", "vlog", "Vlog套装"),
            new ProductPropertySelection("plan", "套餐", "care-2", "随心换2年版")
        ],
        1,
        299m,
        "上海市 **路",
        new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.FromHours(8)));
}
