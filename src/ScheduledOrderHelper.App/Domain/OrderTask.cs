namespace ScheduledOrderHelper.App.Domain;

public sealed class OrderTask
{
    private static readonly HashSet<OrderTaskStatus> TerminalStatuses =
    [
        OrderTaskStatus.Succeeded,
        OrderTaskStatus.SoldOut,
        OrderTaskStatus.NeedsUserAction,
        OrderTaskStatus.TimedOut,
        OrderTaskStatus.Cancelled
    ];

    private OrderTask()
    {
    }

    public Guid Id { get; private init; }

    public required string ProductUrl { get; init; }

    public required string ProductId { get; init; }

    public required string SkuId { get; init; }

    public required string SkuText { get; init; }

    public int Quantity { get; init; }

    public decimal MaximumAmount { get; init; }

    public required string AddressSummary { get; init; }

    public DateTimeOffset ScheduledAt { get; init; }

    public DateTimeOffset Deadline { get; init; }

    public OrderTaskStatus Status { get; private set; }

    public string? VerifiedOrderId { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    public int AttemptCount { get; private set; }

    public static OrderTask Create(
        string productUrl,
        string productId,
        string skuId,
        string skuText,
        int quantity,
        decimal maximumAmount,
        string addressSummary,
        DateTimeOffset scheduledAt) => new()
        {
            Id = Guid.NewGuid(),
            ProductUrl = productUrl,
            ProductId = productId,
            SkuId = skuId,
            SkuText = skuText,
            Quantity = quantity,
            MaximumAmount = maximumAmount,
            AddressSummary = addressSummary,
            ScheduledAt = scheduledAt,
            Deadline = scheduledAt.AddMinutes(10),
            Status = OrderTaskStatus.Scheduled
        };

    public void BeginPreflight()
    {
        EnsureNotTerminal();
        Status = OrderTaskStatus.Preflight;
    }

    public void MarkSucceeded(string orderId, DateTimeOffset verifiedAt)
    {
        EnsureNotTerminal();
        VerifiedOrderId = orderId;
        VerifiedAt = verifiedAt;
        Status = OrderTaskStatus.Succeeded;
    }

    private void EnsureNotTerminal()
    {
        if (TerminalStatuses.Contains(Status))
        {
            throw new InvalidOperationException($"Task is already in terminal state {Status}.");
        }
    }
}
