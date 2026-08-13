using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Security;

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

    public IReadOnlyList<ProductPropertySelection> PropertySelections { get; private init; } = [];

    public int Quantity { get; init; }

    public decimal MaximumAmount { get; init; }

    public required string AddressSummary { get; init; }

    public DateTimeOffset ScheduledAt { get; init; }

    public DateTimeOffset Deadline { get; init; }

    public OrderTaskStatus Status { get; private set; }

    public string? VerifiedOrderId { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    public int AttemptCount { get; private set; }

    public string? FailureReason { get; private set; }

    public IReadOnlySet<string> BaselineOrderIds { get; private set; } =
        new HashSet<string>(StringComparer.Ordinal);

    public bool IsTerminal => TerminalStatuses.Contains(Status);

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

    public static OrderTask Create(
        string productUrl,
        string productId,
        IReadOnlyList<ProductPropertySelection> propertySelections,
        int quantity,
        decimal maximumAmount,
        string addressSummary,
        DateTimeOffset scheduledAt)
    {
        if (propertySelections.Count == 0)
        {
            throw new ArgumentException("At least one product property selection is required.", nameof(propertySelections));
        }

        return new OrderTask
        {
            Id = Guid.NewGuid(),
            ProductUrl = productUrl,
            ProductId = productId,
            SkuId = ProductPropertyIdentity.Create(propertySelections),
            SkuText = ProductPropertyIdentity.Display(propertySelections),
            PropertySelections = propertySelections.ToArray(),
            Quantity = quantity,
            MaximumAmount = maximumAmount,
            AddressSummary = addressSummary,
            ScheduledAt = scheduledAt,
            Deadline = scheduledAt.AddMinutes(10),
            Status = OrderTaskStatus.Scheduled
        };
    }

    internal static OrderTask Restore(
        Guid id,
        string productUrl,
        string productId,
        string skuId,
        string skuText,
        int quantity,
        decimal maximumAmount,
        string addressSummary,
        DateTimeOffset scheduledAt,
        DateTimeOffset deadline,
        OrderTaskStatus status,
        string? verifiedOrderId,
        DateTimeOffset? verifiedAt,
        int attemptCount,
        IEnumerable<string>? baselineOrderIds,
        IEnumerable<ProductPropertySelection>? propertySelections = null,
        string? failureReason = null) => new()
        {
            Id = id,
            ProductUrl = productUrl,
            ProductId = productId,
            SkuId = skuId,
            SkuText = skuText,
            PropertySelections = propertySelections?.ToArray() ?? [],
            Quantity = quantity,
            MaximumAmount = maximumAmount,
            AddressSummary = addressSummary,
            ScheduledAt = scheduledAt,
            Deadline = deadline,
            Status = status,
            VerifiedOrderId = verifiedOrderId,
            VerifiedAt = verifiedAt,
            AttemptCount = attemptCount,
            FailureReason = failureReason,
            BaselineOrderIds = baselineOrderIds is null
                ? new HashSet<string>(StringComparer.Ordinal)
                : new HashSet<string>(baselineOrderIds, StringComparer.Ordinal)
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

    public void SetOrderBaseline(IEnumerable<string> orderIds)
    {
        EnsureNotTerminal();
        BaselineOrderIds = new HashSet<string>(orderIds, StringComparer.Ordinal);
    }

    public void IncrementAttempt()
    {
        EnsureNotTerminal();
        AttemptCount++;
    }

    public void Cancel()
    {
        EnsureNotTerminal();
        Status = OrderTaskStatus.Cancelled;
    }

    public void SetFailureReason(string reason)
    {
        FailureReason = SensitiveDataRedactor.Redact(reason.Trim());
    }

    internal void TransitionTo(OrderTaskStatus nextStatus)
    {
        EnsureNotTerminal();
        Status = nextStatus;
    }

    private void EnsureNotTerminal()
    {
        if (TerminalStatuses.Contains(Status))
        {
            throw new InvalidOperationException($"Task is already in terminal state {Status}.");
        }
    }
}
