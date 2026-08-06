using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Domain;
using ScheduledOrderHelper.App.Storage;

namespace ScheduledOrderHelper.App.Scheduling;

public interface INotificationService
{
    Task ShowSuccessAsync(OrderTask task, CancellationToken cancellationToken);

    Task ShowUserActionAsync(OrderTask task, string reason, CancellationToken cancellationToken);

    Task ShowFinalFailureAsync(OrderTask task, string reason, CancellationToken cancellationToken);
}

public sealed class OrderTaskCoordinator
{
    private static readonly SemaphoreSlim ProcessGate = new(1, 1);
    private static readonly Uri PendingOrdersUri = new(
        "https://buyertrade.taobao.com/trade/itemlist/list_bought_items.htm");

    private readonly ITaskRepository _repository;
    private readonly IBrowserSession _browser;
    private readonly IClock _clock;
    private readonly RetryPolicy _retryPolicy;
    private readonly INotificationService _notifications;

    public OrderTaskCoordinator(
        ITaskRepository repository,
        IBrowserSession browser,
        IClock clock,
        RetryPolicy retryPolicy,
        INotificationService notifications)
    {
        _repository = repository;
        _browser = browser;
        _clock = clock;
        _retryPolicy = retryPolicy;
        _notifications = notifications;
    }

    public async Task<OrderTask> RunAsync(Guid taskId, CancellationToken cancellationToken)
    {
        await ProcessGate.WaitAsync(cancellationToken);
        try
        {
            var task = await _repository.LoadAsync(taskId, cancellationToken)
                ?? throw new InvalidOperationException($"Task {taskId} was not found.");
            if (task.IsTerminal)
            {
                return task;
            }

            if (task.Status is OrderTaskStatus.Submitting or OrderTaskStatus.Verifying)
            {
                return await VerifyRecoveredSubmissionAsync(task, cancellationToken);
            }

            await WaitUntilAsync(task.ScheduledAt.AddMinutes(-2), cancellationToken);
            Transition(task, TaskEvent.BeginPreflight);
            await SaveAsync(task, cancellationToken);

            if (!await _browser.IsLoggedInAsync(cancellationToken))
            {
                return await NeedsUserActionAsync(task, "淘宝登录已失效，请重新登录。", cancellationToken);
            }

            var product = await ReadProductAsync(task, cancellationToken);
            if (!product.Ok)
            {
                return await NeedsUserActionAsync(task, product.Error!.Message, cancellationToken);
            }

            if (product.Data!.SoldOut)
            {
                return await SoldOutAsync(task, cancellationToken);
            }

            if (!MatchesConfiguredProduct(product.Data, task))
            {
                return await NeedsUserActionAsync(task, "商品、SKU 或价格与已确认任务不一致。", cancellationToken);
            }

            var baselineResult = await ReadPendingOrdersAsync(cancellationToken);
            if (!baselineResult.Ok)
            {
                return await NeedsUserActionAsync(task, baselineResult.Error!.Message, cancellationToken);
            }

            task.SetOrderBaseline(baselineResult.Data!.Select(order => order.OrderId));
            Transition(task, TaskEvent.PreflightPassed);
            await SaveAsync(task, cancellationToken);
            await WaitUntilAsync(task.ScheduledAt, cancellationToken);

            while (_clock.UtcNow < task.Deadline)
            {
                product = await ReadProductAsync(task, cancellationToken);
                if (!product.Ok)
                {
                    if (RequiresUser(product.Error!.Kind))
                    {
                        return await NeedsUserActionAsync(task, product.Error.Message, cancellationToken);
                    }

                    await _clock.DelayAsync(_retryPolicy.ErrorDelay(0), cancellationToken);
                    continue;
                }

                if (product.Data!.SoldOut)
                {
                    return await SoldOutAsync(task, cancellationToken);
                }

                var targetSku = product.Data.SkuOptions.SingleOrDefault(option =>
                    option.Id == task.SkuId && Normalize(option.Text) == Normalize(task.SkuText));
                if (!MatchesConfiguredProduct(product.Data, task) || targetSku is null)
                {
                    return await NeedsUserActionAsync(task, "商品或 SKU 与已确认任务不一致。", cancellationToken);
                }

                if (targetSku.Disabled)
                {
                    await _clock.DelayAsync(_retryPolicy.AvailabilityDelay(), cancellationToken);
                    continue;
                }

                Transition(task, TaskEvent.SubmitRequested);
                var purchase = await _browser.BeginPurchaseAsync(task, cancellationToken);
                if (!purchase.Ok)
                {
                    Transition(task, TaskEvent.ExplicitFailure);
                    await SaveAsync(task, cancellationToken);
                    if (RequiresUser(purchase.Error!.Kind))
                    {
                        return await NeedsUserActionAsync(task, purchase.Error.Message, cancellationToken);
                    }

                    await _clock.DelayAsync(_retryPolicy.ErrorDelay(0), cancellationToken);
                    continue;
                }

                var checkout = await _browser.PrepareCheckoutAsync(task, cancellationToken);
                if (!checkout.Ok || !CheckoutGuard.CanSubmit(checkout.Data!, task))
                {
                    return await NeedsUserActionAsync(
                        task,
                        checkout.Error?.Message ?? "确认订单页与已确认任务不一致。",
                        cancellationToken);
                }

                task.IncrementAttempt();
                await SaveAsync(task, cancellationToken);
                var submit = await _browser.SubmitOnceAsync(cancellationToken);
                Transition(task, TaskEvent.SubmitClicked);
                await SaveAsync(task, cancellationToken);
                var explicitlyFailed = submit.Ok && submit.Data!.ExplicitFailure;

                while (_clock.UtcNow < task.Deadline)
                {
                    var currentOrders = await ReadPendingOrdersAsync(cancellationToken);
                    if (currentOrders.Ok)
                    {
                        var match = OrderMatcher.Match(
                            new OrderSnapshot(task.BaselineOrderIds),
                            currentOrders.Data!,
                            task);
                        if (match.Kind == OrderMatchKind.UniqueMatch)
                        {
                            task.MarkSucceeded(match.Order!.OrderId, _clock.UtcNow);
                            await SaveAsync(task, cancellationToken);
                            await _notifications.ShowSuccessAsync(task, cancellationToken);
                            return task;
                        }

                        if (match.Kind == OrderMatchKind.Ambiguous)
                        {
                            return await NeedsUserActionAsync(task, "发现多笔可能匹配的待付款订单。", cancellationToken);
                        }

                        if (explicitlyFailed)
                        {
                            Transition(task, TaskEvent.ExplicitFailure);
                            await SaveAsync(task, cancellationToken);
                            await _clock.DelayAsync(_retryPolicy.ErrorDelay(0), cancellationToken);
                            break;
                        }
                    }
                    else if (RequiresUser(currentOrders.Error!.Kind))
                    {
                        return await NeedsUserActionAsync(task, currentOrders.Error.Message, cancellationToken);
                    }

                    await _clock.DelayAsync(TimeSpan.FromSeconds(1), cancellationToken);
                }
            }

            var finalOrders = await ReadPendingOrdersAsync(cancellationToken);
            if (finalOrders.Ok)
            {
                var finalMatch = OrderMatcher.Match(
                    new OrderSnapshot(task.BaselineOrderIds),
                    finalOrders.Data!,
                    task);
                if (finalMatch.Kind == OrderMatchKind.UniqueMatch)
                {
                    task.MarkSucceeded(finalMatch.Order!.OrderId, _clock.UtcNow);
                    await SaveAsync(task, cancellationToken);
                    await _notifications.ShowSuccessAsync(task, cancellationToken);
                    return task;
                }
                if (finalMatch.Kind == OrderMatchKind.Ambiguous)
                {
                    return await NeedsUserActionAsync(task, "最终核验发现多笔可能匹配的待付款订单。", cancellationToken);
                }
            }

            Transition(task, TaskEvent.DeadlineReached);
            await SaveAsync(task, cancellationToken);
            await _notifications.ShowFinalFailureAsync(task, "十分钟执行窗口已结束。", cancellationToken);
            return task;
        }
        finally
        {
            ProcessGate.Release();
        }
    }

    private async Task<PageResult<ProductPageState>> ReadProductAsync(
        OrderTask task,
        CancellationToken cancellationToken)
    {
        await _browser.NavigateAsync(new Uri(task.ProductUrl), cancellationToken);
        return await _browser.ReadProductAsync(cancellationToken);
    }

    private async Task<PageResult<IReadOnlyList<PendingOrder>>> ReadPendingOrdersAsync(
        CancellationToken cancellationToken)
    {
        await _browser.NavigateAsync(PendingOrdersUri, cancellationToken);
        return await _browser.ReadPendingOrdersAsync(cancellationToken);
    }

    private async Task WaitUntilAsync(DateTimeOffset target, CancellationToken cancellationToken)
    {
        if (_clock.UtcNow < target)
        {
            await _clock.DelayAsync(target - _clock.UtcNow, cancellationToken);
        }
    }

    private async Task<OrderTask> NeedsUserActionAsync(
        OrderTask task,
        string reason,
        CancellationToken cancellationToken)
    {
        Transition(task, TaskEvent.NeedsUserAction);
        await SaveAsync(task, cancellationToken);
        await _notifications.ShowUserActionAsync(task, reason, cancellationToken);
        return task;
    }

    private async Task<OrderTask> SoldOutAsync(OrderTask task, CancellationToken cancellationToken)
    {
        Transition(task, TaskEvent.SoldOut);
        await SaveAsync(task, cancellationToken);
        await _notifications.ShowFinalFailureAsync(task, "目标 SKU 已售罄或商品已下架。", cancellationToken);
        return task;
    }

    private async Task<OrderTask> VerifyRecoveredSubmissionAsync(
        OrderTask task,
        CancellationToken cancellationToken)
    {
        if (task.Status == OrderTaskStatus.Submitting)
        {
            task.TransitionTo(OrderTaskStatus.Verifying);
            await SaveAsync(task, cancellationToken);
        }

        while (_clock.UtcNow < task.Deadline)
        {
            var currentOrders = await ReadPendingOrdersAsync(cancellationToken);
            if (currentOrders.Ok)
            {
                var match = OrderMatcher.Match(
                    new OrderSnapshot(task.BaselineOrderIds),
                    currentOrders.Data!,
                    task);
                if (match.Kind == OrderMatchKind.UniqueMatch)
                {
                    task.MarkSucceeded(match.Order!.OrderId, _clock.UtcNow);
                    await SaveAsync(task, cancellationToken);
                    await _notifications.ShowSuccessAsync(task, cancellationToken);
                    return task;
                }

                if (match.Kind == OrderMatchKind.Ambiguous)
                {
                    return await NeedsUserActionAsync(task, "恢复核验发现多笔可能匹配的待付款订单。", cancellationToken);
                }
            }
            else if (RequiresUser(currentOrders.Error!.Kind))
            {
                return await NeedsUserActionAsync(task, currentOrders.Error.Message, cancellationToken);
            }

            await _clock.DelayAsync(TimeSpan.FromSeconds(1), cancellationToken);
        }

        var finalOrders = await ReadPendingOrdersAsync(cancellationToken);
        if (finalOrders.Ok)
        {
            var finalMatch = OrderMatcher.Match(
                new OrderSnapshot(task.BaselineOrderIds),
                finalOrders.Data!,
                task);
            if (finalMatch.Kind == OrderMatchKind.UniqueMatch)
            {
                task.MarkSucceeded(finalMatch.Order!.OrderId, _clock.UtcNow);
                await SaveAsync(task, cancellationToken);
                await _notifications.ShowSuccessAsync(task, cancellationToken);
                return task;
            }
            if (finalMatch.Kind == OrderMatchKind.Ambiguous)
            {
                return await NeedsUserActionAsync(task, "最终恢复核验发现多笔可能匹配的待付款订单。", cancellationToken);
            }
        }

        Transition(task, TaskEvent.DeadlineReached);
        await SaveAsync(task, cancellationToken);
        await _notifications.ShowFinalFailureAsync(task, "十分钟执行窗口已结束。", cancellationToken);
        return task;
    }

    private Task SaveAsync(OrderTask task, CancellationToken cancellationToken) =>
        _repository.SaveAsync(task, cancellationToken);

    private static bool MatchesConfiguredProduct(ProductPageState product, OrderTask task) =>
        !product.Ambiguous &&
        product.ProductId == task.ProductId &&
        product.Price is not null &&
        product.Price <= task.MaximumAmount &&
        product.SkuOptions.Any(option => option.Id == task.SkuId && Normalize(option.Text) == Normalize(task.SkuText));

    private static bool RequiresUser(PageFailureKind kind) => kind is
        PageFailureKind.LoginRequired or
        PageFailureKind.CaptchaRequired or
        PageFailureKind.RiskControl or
        PageFailureKind.Ambiguous;

    private static string Normalize(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static void Transition(OrderTask task, TaskEvent taskEvent) =>
        task.TransitionTo(TaskStateMachine.Apply(task.Status, taskEvent));
}
