using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Domain;
using ScheduledOrderHelper.App.Storage;

namespace ScheduledOrderHelper.Tests.Storage;

public sealed class JsonTaskRepositoryTests
{
    [Fact]
    public async Task SaveAsync_RoundTripsOrderedProductPropertySelections()
    {
        var directory = Directory.CreateTempSubdirectory("scheduled-order-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            ProductPropertySelection[] selections =
            [
                new("color", "颜色分类", "vlog", "Vlog套装"),
                new("plan", "套餐", "care-2", "随心换2年版")
            ];
            var task = OrderTask.Create(
                "https://detail.tmall.com/item.htm?id=1046554919824",
                "1046554919824",
                selections,
                1,
                299m,
                "上海市***路",
                new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.FromHours(8)));

            await repository.SaveAsync(task, CancellationToken.None);
            var loaded = await repository.LoadAsync(task.Id, CancellationToken.None);

            Assert.NotNull(loaded);
            Assert.Equal(selections, loaded.PropertySelections);
            Assert.Equal("color=vlog|plan=care-2", loaded.SkuId);
            Assert.Equal("Vlog套装 / 随心换2年版", loaded.SkuText);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task SaveAsync_LegacyTask_OmitsOptionalPropertyPathAndLoadsEmptyPath()
    {
        var directory = Directory.CreateTempSubdirectory("scheduled-order-tests-");
        try
        {
            var path = Path.Combine(directory.FullName, "tasks.json");
            var repository = new JsonTaskRepository(path);
            var task = CreateTask();

            await repository.SaveAsync(task, CancellationToken.None);
            var json = await File.ReadAllTextAsync(path);
            var loaded = await repository.LoadAsync(task.Id, CancellationToken.None);

            Assert.DoesNotContain("propertySelections", json, StringComparison.OrdinalIgnoreCase);
            Assert.NotNull(loaded);
            Assert.Empty(loaded.PropertySelections);
            Assert.Equal("sku-blue", loaded.SkuId);
            Assert.Equal("蓝色", loaded.SkuText);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task SaveAsync_RoundTripsTaskAndLeavesNoTemporaryFile()
    {
        var directory = Directory.CreateTempSubdirectory("scheduled-order-tests-");
        try
        {
            var path = Path.Combine(directory.FullName, "tasks.json");
            var repository = new JsonTaskRepository(path);
            var scheduledAt = new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.FromHours(8));
            var original = OrderTask.Create(
                "https://detail.tmall.com/item.htm?id=1046554919824",
                "1046554919824",
                "sku-1",
                "红色",
                1,
                299m,
                "上海市***路",
                scheduledAt);

            await repository.SaveAsync(original, CancellationToken.None);
            var loaded = await repository.LoadAsync(original.Id, CancellationToken.None);

            Assert.NotNull(loaded);
            Assert.Equal(original.Id, loaded.Id);
            Assert.Equal("1046554919824", loaded.ProductId);
            Assert.Equal("sku-1", loaded.SkuId);
            Assert.Equal(299m, loaded.MaximumAmount);
            Assert.Equal(scheduledAt.AddMinutes(10), loaded.Deadline);
            Assert.Equal(OrderTaskStatus.Scheduled, loaded.Status);
            Assert.Empty(Directory.GetFiles(directory.FullName, "*.tmp"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task SaveAsync_SameTaskTwice_ReplacesStoredVersion()
    {
        var directory = Directory.CreateTempSubdirectory("scheduled-order-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            var task = CreateTask();
            await repository.SaveAsync(task, CancellationToken.None);
            task.BeginPreflight();

            await repository.SaveAsync(task, CancellationToken.None);
            var active = await repository.GetActiveAsync(CancellationToken.None);

            Assert.NotNull(active);
            Assert.Equal(task.Id, active.Id);
            Assert.Equal(OrderTaskStatus.Preflight, active.Status);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task SaveAsync_RoundTripsRedactedFailureReason()
    {
        var directory = Directory.CreateTempSubdirectory("scheduled-order-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            var task = CreateTask();
            task.TransitionTo(OrderTaskStatus.NeedsUserAction);
            task.SetFailureReason("地址不一致：北京市朝阳区测试路 1 号，电话 13812345678");

            await repository.SaveAsync(task, CancellationToken.None);
            var loaded = await repository.LoadAsync(task.Id, CancellationToken.None);

            Assert.NotNull(loaded);
            Assert.Contains("地址不一致", loaded.FailureReason);
            Assert.DoesNotContain("13812345678", loaded.FailureReason);
            Assert.DoesNotContain("测试路", loaded.FailureReason);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task TryCancelAsync_WhenLatestStateIsVerifying_PreservesVerificationState()
    {
        var directory = Directory.CreateTempSubdirectory("scheduled-order-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            var task = CreateTask();
            await repository.SaveAsync(task, CancellationToken.None);

            var coordinatorCopy = await repository.LoadAsync(task.Id, CancellationToken.None);
            Assert.NotNull(coordinatorCopy);
            coordinatorCopy.TransitionTo(OrderTaskStatus.Verifying);
            await repository.SaveAsync(coordinatorCopy, CancellationToken.None);

            var result = await repository.TryCancelAsync(task.Id, CancellationToken.None);
            var persisted = await repository.LoadAsync(task.Id, CancellationToken.None);

            Assert.Equal(CancelTaskOutcome.RequiresVerification, result.Outcome);
            Assert.Equal(OrderTaskStatus.Verifying, result.Task.Status);
            Assert.Equal(OrderTaskStatus.Verifying, persisted!.Status);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task TryCancelAsync_WhenLatestStateIsTerminal_DoesNotOverwriteIt()
    {
        var directory = Directory.CreateTempSubdirectory("scheduled-order-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            var task = CreateTask();
            task.TransitionTo(OrderTaskStatus.Verifying);
            task.MarkSucceeded("order-1", task.ScheduledAt.AddSeconds(5));
            await repository.SaveAsync(task, CancellationToken.None);

            var result = await repository.TryCancelAsync(task.Id, CancellationToken.None);
            var persisted = await repository.LoadAsync(task.Id, CancellationToken.None);

            Assert.Equal(CancelTaskOutcome.AlreadyTerminal, result.Outcome);
            Assert.Equal(OrderTaskStatus.Succeeded, persisted!.Status);
            Assert.Equal("order-1", persisted.VerifiedOrderId);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task SaveAsync_StaleNonterminalCopy_CannotOverwritePersistedCancellation()
    {
        var directory = Directory.CreateTempSubdirectory("scheduled-order-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            var task = CreateTask();
            await repository.SaveAsync(task, CancellationToken.None);
            var staleCoordinatorCopy = await repository.LoadAsync(task.Id, CancellationToken.None);
            Assert.NotNull(staleCoordinatorCopy);

            var cancelled = await repository.TryCancelAsync(task.Id, CancellationToken.None);
            Assert.Equal(CancelTaskOutcome.Cancelled, cancelled.Outcome);
            staleCoordinatorCopy.TransitionTo(OrderTaskStatus.Submitting);
            await Assert.ThrowsAsync<TaskPersistenceConflictException>(() =>
                repository.SaveAsync(staleCoordinatorCopy, CancellationToken.None));

            var persisted = await repository.LoadAsync(task.Id, CancellationToken.None);
            Assert.Equal(OrderTaskStatus.Cancelled, persisted!.Status);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task TryCreateAsync_WhenActiveTaskExists_RejectsSecondTask()
    {
        var directory = Directory.CreateTempSubdirectory("scheduled-order-tests-");
        try
        {
            var repository = new JsonTaskRepository(Path.Combine(directory.FullName, "tasks.json"));
            var first = CreateTask();
            var second = CreateTask();

            var firstCreated = await repository.TryCreateAsync(first, CancellationToken.None);
            var secondCreated = await repository.TryCreateAsync(second, CancellationToken.None);

            Assert.True(firstCreated);
            Assert.False(secondCreated);
            Assert.Equal(first.Id, (await repository.GetActiveAsync(CancellationToken.None))!.Id);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static OrderTask CreateTask() => OrderTask.Create(
        "https://item.taobao.com/item.htm?id=123456",
        "123456",
        "sku-blue",
        "蓝色",
        1,
        99m,
        "北京市***街",
        new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.FromHours(8)));
}
