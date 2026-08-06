using ScheduledOrderHelper.App.Domain;
using ScheduledOrderHelper.App.Storage;

namespace ScheduledOrderHelper.Tests.Storage;

public sealed class JsonTaskRepositoryTests
{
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
