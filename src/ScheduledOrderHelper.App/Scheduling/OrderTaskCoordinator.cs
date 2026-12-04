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
    private readonly IDiagnosticLogger _diagnostics;

    public OrderTaskCoordinator(
        ITaskRepository repository,
        IBrowserSession browser,
        IClock clock,
        RetryPolicy retryPolicy,
        INotificationService notifications,
        IDiagnosticLogger? diagnostics = null)
    {
        _repository = repository;
        _browser = browser;
        _clock = clock;
        _retryPolicy = retryPolicy;
        _notifications = notifications;
        _diagnostics = diagnostics ?? NullDiagnosticLogger.Instance;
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

            bool loggedIn;
            try
            {
                loggedIn = await _browser.IsLoggedInAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                return await NeedsUserActionAsync(
                    task,
                    $"无法确认淘宝登录状态：{exception.Message}",
                    cancellationToken);
            }

            if (!loggedIn)
            {
                return await NeedsUserActionAsync(task, "淘宝登录已失效，请重新登录。", cancellationToken);
            }

            var product = await ReadProductAsync(task, cancellationToken);
            while (!product.Ok &&
                   !RequiresUser(product.Error!.Kind) &&
                   _clock.UtcNow < task.ScheduledAt)
            {
                await _clock.DelayAsync(_retryPolicy.ErrorDelay(0), cancellationToken);
                product = await ReadProductAsync(task, cancellationToken);
            }

            if (!product.Ok)
            {
                return await NeedsUserActionAsync(task, product.Error!.Message, cancellationToken);
            }

            var preflightSelection = ProductSelectionGuard.Evaluate(product.Data!, task, requirePrice: false);
            if (preflightSelection.State == ProductSelectionState.SoldOut)
            {
                return await SoldOutAsync(task, cancellationToken);
            }

            if (preflightSelection.State is ProductSelectionState.Mismatch or ProductSelectionState.Ambiguous)
            {
                return await NeedsUserActionAsync(task, preflightSelection.Message, cancellationToken);
            }

            var baselineResult = await ReadPendingOrdersAsync(cancellationToken);
            while (!baselineResult.Ok &&
                   !RequiresUser(baselineResult.Error!.Kind) &&
                   _clock.UtcNow < task.ScheduledAt)
            {
                await _clock.DelayAsync(_retryPolicy.ErrorDelay(0), cancellationToken);
                baselineResult = await ReadPendingOrdersAsync(cancellationToken);
            }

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

                var selection = ProductSelectionGuard.Evaluate(product.Data!, task, requirePrice: false);
                if (selection.State == ProductSelectionState.SoldOut)
                {
                    return await SoldOutAsync(task, cancellationToken);
                }

                if (selection.State is ProductSelectionState.Mismatch or ProductSelectionState.Ambiguous)
                {
                    return await NeedsUserActionAsync(task, selection.Message, cancellationToken);
                }

                if (selection.State == ProductSelectionState.Waiting)
                {
                    await _clock.DelayAsync(_retryPolicy.AvailabilityDelay(), cancellationToken);
                    continue;
                }

                PageResult<PurchaseStartResult>? purchase = null;
                var samePageAttempt = 0;
                while (_clock.UtcNow < task.Deadline)
                {
                    Transition(task, TaskEvent.SubmitRequested);
                    purchase = await TryPageAsync(
                        () => _browser.BeginPurchaseAsync(task, cancellationToken),
                        "打开确认订单页失败",
                        cancellationToken);
                    if (!purchase.Ok)
                    {
                        Transition(task, TaskEvent.ExplicitFailure);
                        await SaveAsync(task, cancellationToken);
                        if (RequiresUser(purchase.Error!.Kind))
                        {
                            return await NeedsUserActionAsync(task, purchase.Error.Message, cancellationToken);
                        }

                        await _clock.DelayAsync(_retryPolicy.ErrorDelay(0), cancellationToken);
                        purchase = null;
                        break;
                    }

                    if (purchase.Data?.Clicked == true)
                    {
                        break;
                    }

                    samePageAttempt++;
                    await LogPurchaseWaitAsync(
                        task,
                        purchase.Data?.WaitReason ?? "unspecified",
                        samePageAttempt,
                        cancellationToken);
                    Transition(task, TaskEvent.ExplicitFailure);
                    await SaveAsync(task, cancellationToken);
                    await _clock.DelayAsync(_retryPolicy.AvailabilityDelay(), cancellationToken);
                    if (samePageAttempt >= 3)
                    {
                        purchase = null;
                        break;
                    }
                }

                if (purchase?.Data?.Clicked != true)
                {
                    continue;
                }

                var checkout = await TryPageAsync(
                    () => _browser.PrepareCheckoutAsync(task, cancellationToken),
                    "读取确认订单页失败",
                    cancellationToken);
                if (!checkout.Ok)
                {
                    if (RequiresUser(checkout.Error!.Kind))
                    {
                        return await NeedsUserActionAsync(task, checkout.Error.Message, cancellationToken);
                    }

                    Transition(task, TaskEvent.ExplicitFailure);
                    await SaveAsync(task, cancellationToken);
                    await _clock.DelayAsync(_retryPolicy.ErrorDelay(0), cancellationToken);
                    continue;
                }

                var checkoutEvaluation = CheckoutGuard.Evaluate(checkout.Data!, task);
                if (!checkoutEvaluation.CanSubmit)
                {
                    return await NeedsUserActionAsync(
                        task,
                        checkoutEvaluation.Message,
                        cancellationToken);
                }

                task.IncrementAttempt();
                await SaveAsync(task, cancellationToken);
                var submit = await TryPageAsync(
                    () => _browser.SubmitOnceAsync(cancellationToken),
                    "提交结果暂时无法确认",
                    cancellationToken);
                Transition(task, TaskEvent.SubmitClicked);
                await SaveAsync(task, cancellationToken);
                if (!submit.Ok && RequiresUser(submit.Error!.Kind))
                {
                    if (submit.Error.Kind is PageFailureKind.CaptchaRequired or PageFailureKind.RiskControl)
                    {
                        var safetyCheck = await ReadPendingOrdersAsync(cancellationToken);
                        if (safetyCheck.Ok)
                        {
                            var safetyMatch = OrderMatcher.Match(
                                new OrderSnapshot(task.BaselineOrderIds),
                                safetyCheck.Data!,
                                task);
                            if (safetyMatch.Kind == OrderMatchKind.UniqueMatch)
                            {
                                task.MarkSucceeded(safetyMatch.Order!.OrderId, _clock.UtcNow);
                                await SaveAsync(task, cancellationToken);
                                await _notifications.ShowSuccessAsync(task, cancellationToken);
                                return task;
                            }

                            if (safetyMatch.Kind == OrderMatchKind.Ambiguous)
                            {
                                return await NeedsUserActionAsync(
                                    task,
                                    "安全验证后发现订单证据不完整或存在多个候选，请人工检查待付款订单。",
                                    cancellationToken);
                            }
                        }
                    }

                    return await NeedsUserActionAsync(task, submit.Error.Message, cancellationToken);
                }

                var explicitlySoldOut = submit.Ok &&
                                        submit.Data!.ExplicitFailure &&
                                        submit.Data.FailureKind == PageFailureKind.SoldOut;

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

                        if (explicitlySoldOut)
                        {
                            return await SoldOutAsync(task, cancellationToken);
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
        return await TryPageAsync(async () =>
        {
            await _browser.NavigateAsync(new Uri(task.ProductUrl), cancellationToken);
            return await _browser.ReadProductAsync(cancellationToken);
        }, "读取商品页失败", cancellationToken);
    }

    private async Task<PageResult<IReadOnlyList<PendingOrder>>> ReadPendingOrdersAsync(
        CancellationToken cancellationToken)
    {
        return await TryPageAsync(async () =>
        {
            await _browser.NavigateAsync(PendingOrdersUri, cancellationToken);
            return await _browser.ReadPendingOrdersAsync(cancellationToken);
        }, "读取待付款订单失败", cancellationToken);
    }

    private static async Task<PageResult<T>> TryPageAsync<T>(
        Func<Task<PageResult<T>>> action,
        string context,
        CancellationToken cancellationToken)
    {
        try
        {
            return await action();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return PageResult<T>.Failure(PageFailureKind.Network, $"{context}：{exception.Message}");
        }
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
        task.SetFailureReason(reason);
        await SaveAsync(task, cancellationToken);
        try
        {
            await _diagnostics.LogAsync(
                "NeedsUserAction",
                $"Task {task.Id} reason={task.FailureReason}",
                cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
        }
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

    private async Task SaveAsync(OrderTask task, CancellationToken cancellationToken)
    {
        await _repository.SaveAsync(task, cancellationToken);
        try
        {
            await _diagnostics.LogAsync(
                "Task",
                $"Task {task.Id} status={task.Status} product={task.ProductId} attempts={task.AttemptCount}",
                cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Diagnostics must never change ordering behavior or task persistence.
        }
    }

    private async Task LogPurchaseWaitAsync(
        OrderTask task,
        string reason,
        int samePageAttempt,
        CancellationToken cancellationToken)
    {
        try
        {
            await _diagnostics.LogAsync(
                "PurchaseWait",
                $"Task {task.Id} reason={reason} samePageAttempt={samePageAttempt}",
                cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Diagnostics must never change ordering behavior.
        }
    }

    private static bool RequiresUser(PageFailureKind kind) => kind is
        PageFailureKind.LoginRequired or
        PageFailureKind.CaptchaRequired or
        PageFailureKind.RiskControl or
        PageFailureKind.Ambiguous;

    private static void Transition(OrderTask task, TaskEvent taskEvent) =>
        task.TransitionTo(TaskStateMachine.Apply(task.Status, taskEvent));
}
