using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Domain;
using ScheduledOrderHelper.App.Scheduling;
using ScheduledOrderHelper.App.Storage;
using ScheduledOrderHelper.Tests.Fakes;

namespace ScheduledOrderHelper.Tests.Scheduling;

public sealed class OrderTaskCoordinatorTests
{
    [Fact]
    public async Task RunAsync_PurchasePageBecomesTransientShell_ReloadsProductBeforeRetry()
    {
        var now = new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero);
        var task = CreateDynamicTask(now);
        var browser = new FakeBrowserSession(
            [new SubmitResult(true, false, PageFailureKind.None, "accepted")],
            [[], []])
        {
            DefaultProductState = DynamicProduct(disabled: false)
        };
        browser.PurchaseResults.Enqueue(PageResult<PurchaseStartResult>.Failure(
            PageFailureKind.Navigation,
            "商品页仍在加载。"));
        browser.PurchaseResults.Enqueue(PageResult<PurchaseStartResult>.Success(
            new PurchaseStartResult(true, task.SkuId, task.Quantity)
            {
                SelectedProperties = task.PropertySelections
            }));
        var notifications = new FakeNotificationService();
        var directory = Directory.CreateTempSubdirectory("coordinator-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            await repository.SaveAsync(task, CancellationToken.None);
            var coordinator = new OrderTaskCoordinator(
                repository,
                browser,
                new FakeClock(now),
                new RetryPolicy(new Random(7)),
                notifications);

            var result = await coordinator.RunAsync(task.Id, CancellationToken.None);

            Assert.Equal(OrderTaskStatus.TimedOut, result.Status);
            Assert.Equal(0, notifications.UserActionCount);
            Assert.Equal(2, browser.PurchaseCalls);
            Assert.Equal(3, browser.NavigationHistory.Count(uri => uri.AbsoluteUri == task.ProductUrl));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_SelectionUpdateLag_RetriesPurchaseOnSameProductPage()
    {
        var now = new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero);
        var task = CreateDynamicTask(now);
        var browser = new FakeBrowserSession(
            [new SubmitResult(true, false, PageFailureKind.None, "accepted")],
            [[], []])
        {
            DefaultProductState = DynamicProduct(disabled: false)
        };
        browser.PurchaseResults.Enqueue(PageResult<PurchaseStartResult>.Success(
            new PurchaseStartResult(false, task.SkuId, task.Quantity)));
        browser.PurchaseResults.Enqueue(PageResult<PurchaseStartResult>.Success(
            new PurchaseStartResult(true, task.SkuId, task.Quantity)
            {
                SelectedProperties = task.PropertySelections
            }));
        var notifications = new FakeNotificationService();
        var directory = Directory.CreateTempSubdirectory("coordinator-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            await repository.SaveAsync(task, CancellationToken.None);
            var coordinator = new OrderTaskCoordinator(
                repository,
                browser,
                new FakeClock(now),
                new RetryPolicy(new Random(7)),
                notifications);

            var result = await coordinator.RunAsync(task.Id, CancellationToken.None);

            Assert.Equal(OrderTaskStatus.TimedOut, result.Status);
            Assert.Equal(0, notifications.UserActionCount);
            Assert.Equal(2, browser.PurchaseCalls);
            Assert.Equal(2, browser.NavigationHistory.Count(uri => uri.AbsoluteUri == task.ProductUrl));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_ThreePurchaseWaits_ReloadsProductAndLogsReason()
    {
        var now = new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero);
        var task = CreateDynamicTask(now);
        var browser = new FakeBrowserSession(
            [new SubmitResult(true, false, PageFailureKind.None, "accepted")],
            [[], []])
        {
            DefaultProductState = DynamicProduct(disabled: false)
        };
        for (var attempt = 0; attempt < 3; attempt++)
        {
            browser.PurchaseResults.Enqueue(PageResult<PurchaseStartResult>.Success(
                new PurchaseStartResult(false, task.SkuId, task.Quantity)
                {
                    WaitReason = "buyButtonUnavailable"
                }));
        }
        browser.PurchaseResults.Enqueue(PageResult<PurchaseStartResult>.Success(
            new PurchaseStartResult(true, task.SkuId, task.Quantity)
            {
                SelectedProperties = task.PropertySelections
            }));
        var diagnostics = new CapturingDiagnosticLogger();
        var directory = Directory.CreateTempSubdirectory("coordinator-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            await repository.SaveAsync(task, CancellationToken.None);
            var coordinator = new OrderTaskCoordinator(
                repository,
                browser,
                new FakeClock(now),
                new RetryPolicy(new Random(7)),
                new FakeNotificationService(),
                diagnostics);

            await coordinator.RunAsync(task.Id, CancellationToken.None);

            Assert.Equal(4, browser.PurchaseCalls);
            Assert.Equal(3, browser.NavigationHistory.Count(uri => uri.AbsoluteUri == task.ProductUrl));
            Assert.Contains(diagnostics.Messages, message =>
                message.Contains("buyButtonUnavailable", StringComparison.Ordinal) &&
                message.Contains("samePageAttempt=3", StringComparison.Ordinal));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_MissingProductPagePrice_ContinuesToCheckoutAmountValidation()
    {
        var now = new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero);
        var task = CreateDynamicTask(now);
        var product = DynamicProduct(disabled: false);
        product = new ProductPageState
        {
            ProductId = product.ProductId,
            Title = product.Title,
            Price = null,
            PropertyGroups = product.PropertyGroups
        };
        var browser = new FakeBrowserSession([], [[]]) { DefaultProductState = product };
        var notifications = new FakeNotificationService();
        var directory = Directory.CreateTempSubdirectory("coordinator-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            await repository.SaveAsync(task, CancellationToken.None);
            var coordinator = new OrderTaskCoordinator(
                repository,
                browser,
                new FakeClock(now),
                new RetryPolicy(new Random(7)),
                notifications);

            var result = await coordinator.RunAsync(task.Id, CancellationToken.None);
            Assert.Equal(OrderTaskStatus.TimedOut, result.Status);
            Assert.Equal(0, notifications.UserActionCount);
            Assert.Equal(1, browser.PurchaseCalls);
            Assert.Equal(1, browser.SubmitCalls);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
    [Fact]
    public async Task RunAsync_DynamicTargetDisabledTwiceThenEnabled_PurchasesOnceWithoutSubstitution()
    {
        var now = new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero);
        var task = CreateDynamicTask(now);
        var disabled = DynamicProduct(disabled: true);
        var enabled = DynamicProduct(disabled: false);
        var browser = new FakeBrowserSession(
            [new SubmitResult(true, false, PageFailureKind.None, "accepted")],
            [[], []])
        {
            DefaultProductState = enabled
        };
        browser.ProductStates.Enqueue(disabled);
        browser.ProductStates.Enqueue(disabled);
        browser.ProductStates.Enqueue(disabled);
        browser.ProductStates.Enqueue(enabled);
        var directory = Directory.CreateTempSubdirectory("coordinator-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            await repository.SaveAsync(task, CancellationToken.None);
            var coordinator = new OrderTaskCoordinator(repository, browser, new FakeClock(now),
                new RetryPolicy(new Random(7)), new FakeNotificationService());

            var result = await coordinator.RunAsync(task.Id, CancellationToken.None);

            Assert.Equal(1, browser.PurchaseCalls);
            Assert.Equal(1, browser.SubmitCalls);
            Assert.Equal(OrderTaskStatus.TimedOut, result.Status);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_DynamicTargetRemainsDisabledForWindow_TimesOutWithoutPurchase()
    {
        var now = new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero);
        var task = CreateDynamicTask(now);
        var browser = new FakeBrowserSession([], [[]])
        {
            DefaultProductState = DynamicProduct(disabled: true)
        };
        var directory = Directory.CreateTempSubdirectory("coordinator-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            await repository.SaveAsync(task, CancellationToken.None);
            var coordinator = new OrderTaskCoordinator(repository, browser, new FakeClock(now),
                new RetryPolicy(new Random(7)), new FakeNotificationService());

            var result = await coordinator.RunAsync(task.Id, CancellationToken.None);

            Assert.Equal(0, browser.PurchaseCalls);
            Assert.Equal(0, browser.SubmitCalls);
            Assert.Equal(OrderTaskStatus.TimedOut, result.Status);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_NetworkFailureAfterClick_DoesNotSubmitAgain()
    {
        var now = new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero);
        var task = CreateTask(now);
        var browser = new FakeBrowserSession(
            [
                new SubmitResult(false, true, PageFailureKind.Network, "busy"),
                new SubmitResult(true, false, PageFailureKind.None, "accepted")
            ],
            [[], [], []]);
        var notifications = new FakeNotificationService();
        var clock = new FakeClock(now);
        var directory = Directory.CreateTempSubdirectory("coordinator-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            await repository.SaveAsync(task, CancellationToken.None);
            var coordinator = new OrderTaskCoordinator(
                repository,
                browser,
                clock,
                new RetryPolicy(new Random(7)),
                notifications);

            var result = await coordinator.RunAsync(task.Id, CancellationToken.None);

            Assert.Equal(1, browser.SubmitCalls);
            Assert.Equal(OrderTaskStatus.TimedOut, result.Status);
            Assert.Equal(0, notifications.SuccessCount);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_AcceptedButOrderUnknown_DoesNotSubmitAgainBeforeTimeout()
    {
        var now = new DateTimeOffset(2026, 8, 8, 2, 10, 0, TimeSpan.Zero);
        var task = CreateTask(now.AddMinutes(-9).AddSeconds(-59));
        var browser = new FakeBrowserSession(
            [new SubmitResult(true, false, PageFailureKind.None, "accepted")],
            [[], [], []]);
        var notifications = new FakeNotificationService();
        var directory = Directory.CreateTempSubdirectory("coordinator-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            await repository.SaveAsync(task, CancellationToken.None);
            var coordinator = new OrderTaskCoordinator(
                repository,
                browser,
                new FakeClock(now),
                new RetryPolicy(new Random(7)),
                notifications);

            var result = await coordinator.RunAsync(task.Id, CancellationToken.None);

            Assert.Equal(1, browser.SubmitCalls);
            Assert.Equal(OrderTaskStatus.TimedOut, result.Status);
            Assert.Equal(1, notifications.FinalFailureCount);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_RecoveredVerifyingTask_ChecksOrdersWithoutSubmittingAgain()
    {
        var scheduledAt = new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero);
        var task = CreateTask(scheduledAt);
        task.SetOrderBaseline([]);
        task.TransitionTo(OrderTaskStatus.Verifying);
        var browser = new FakeBrowserSession([], [[Candidate("new-1", scheduledAt.AddSeconds(1))]]);
        var notifications = new FakeNotificationService();
        var directory = Directory.CreateTempSubdirectory("coordinator-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            await repository.SaveAsync(task, CancellationToken.None);
            var coordinator = new OrderTaskCoordinator(
                repository,
                browser,
                new FakeClock(scheduledAt.AddSeconds(2)),
                new RetryPolicy(new Random(7)),
                notifications);

            var result = await coordinator.RunAsync(task.Id, CancellationToken.None);

            Assert.Equal(0, browser.SubmitCalls);
            Assert.Equal(OrderTaskStatus.Succeeded, result.Status);
            Assert.Equal("new-1", result.VerifiedOrderId);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_TransientNavigationFailureDuringAttempts_RetriesWithoutStrandingTask()
    {
        var now = new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero);
        var task = CreateTask(now);
        var browser = new FakeBrowserSession(
            [new SubmitResult(false, false, PageFailureKind.None, "unknown")],
            [[], [Candidate("new-1", task.ScheduledAt.AddSeconds(2))]]);
        browser.NavigationFailures.Add(3);
        var directory = Directory.CreateTempSubdirectory("coordinator-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            await repository.SaveAsync(task, CancellationToken.None);
            var coordinator = new OrderTaskCoordinator(
                repository,
                browser,
                new FakeClock(now),
                new RetryPolicy(new Random(7)),
                new FakeNotificationService());

            var result = await coordinator.RunAsync(task.Id, CancellationToken.None);

            Assert.Equal(OrderTaskStatus.Succeeded, result.Status);
            Assert.Equal(1, browser.SubmitCalls);
            Assert.True(browser.NavigationCalls >= 5);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_LoginScriptException_EndsInNeedsUserActionInsteadOfStranding()
    {
        var now = new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero);
        var task = CreateTask(now);
        var browser = new FakeBrowserSession([], []) { ThrowOnLoginCheck = true };
        var directory = Directory.CreateTempSubdirectory("coordinator-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            await repository.SaveAsync(task, CancellationToken.None);
            var coordinator = new OrderTaskCoordinator(
                repository,
                browser,
                new FakeClock(now),
                new RetryPolicy(new Random(7)),
                new FakeNotificationService());

            var result = await coordinator.RunAsync(task.Id, CancellationToken.None);

            Assert.Equal(OrderTaskStatus.NeedsUserAction, result.Status);
            Assert.Equal(OrderTaskStatus.NeedsUserAction, (await repository.LoadAsync(task.Id, CancellationToken.None))!.Status);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_CaptchaAfterSubmit_StopsForUserWithoutNavigatingToOrdersAgain()
    {
        var now = new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero);
        var task = CreateTask(now);
        var browser = new FakeBrowserSession([], [[]])
        {
            SubmitPageFailure = new PageError(PageFailureKind.CaptchaRequired, "captcha")
        };
        var directory = Directory.CreateTempSubdirectory("coordinator-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            await repository.SaveAsync(task, CancellationToken.None);
            var coordinator = new OrderTaskCoordinator(
                repository, browser, new FakeClock(now), new RetryPolicy(new Random(7)), new FakeNotificationService());

            var result = await coordinator.RunAsync(task.Id, CancellationToken.None);

            Assert.Equal(OrderTaskStatus.NeedsUserAction, result.Status);
            Assert.Equal(1, browser.SubmitCalls);
            Assert.Equal(4, browser.NavigationCalls);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_ExplicitSoldOutAfterSubmitAndNoOrder_StopsWithoutRetry()
    {
        var now = new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero);
        var task = CreateTask(now);
        var browser = new FakeBrowserSession(
            [new SubmitResult(false, true, PageFailureKind.SoldOut, "sold out")],
            [[], []]);
        var directory = Directory.CreateTempSubdirectory("coordinator-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            await repository.SaveAsync(task, CancellationToken.None);
            var coordinator = new OrderTaskCoordinator(
                repository, browser, new FakeClock(now), new RetryPolicy(new Random(7)), new FakeNotificationService());

            var result = await coordinator.RunAsync(task.Id, CancellationToken.None);

            Assert.Equal(OrderTaskStatus.SoldOut, result.Status);
            Assert.Equal(1, browser.SubmitCalls);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static PendingOrder Candidate(string id, DateTimeOffset createdAt) => new(
        id,
        "1046554919824",
        "sku-red",
        "红色",
        1,
        299m,
        createdAt);

    private static OrderTask CreateTask(DateTimeOffset scheduledAt) => OrderTask.Create(
        "https://detail.tmall.com/item.htm?id=1046554919824",
        "1046554919824",
        "sku-red",
        "红色",
        1,
        299m,
        "上海市***路",
        scheduledAt);

    private static OrderTask CreateDynamicTask(DateTimeOffset scheduledAt) => OrderTask.Create(
        "https://detail.tmall.com/item.htm?id=1046554919824",
        "1046554919824",
        [
            new ProductPropertySelection("color", "颜色分类", "pearl", "标准套装 珠光白（敬请期待）"),
            new ProductPropertySelection("plan", "套餐", "care-2", "随心换2年版")
        ],
        1,
        399m,
        "上海市 **路",
        scheduledAt);

    private static ProductPageState DynamicProduct(bool disabled) => new()
    {
        ProductId = "1046554919824",
        Title = "测试多属性商品",
        Price = disabled ? null : 399m,
        PropertyGroups =
        [
            new ProductPropertyGroup("color", "颜色分类",
            [
                new ProductPropertyOption("standard", "标准套装", false, false),
                new ProductPropertyOption("pearl", "标准套装 珠光白（敬请期待）", disabled, !disabled)
            ]),
            new ProductPropertyGroup("plan", "套餐",
            [
                new ProductPropertyOption("care-2", "随心换2年版", false, true)
            ])
        ]
    };

    private sealed class CapturingDiagnosticLogger : IDiagnosticLogger
    {
        public List<string> Messages { get; } = [];

        public Task LogAsync(string category, string message, CancellationToken cancellationToken)
        {
            Messages.Add($"{category}: {message}");
            return Task.CompletedTask;
        }
    }

}
