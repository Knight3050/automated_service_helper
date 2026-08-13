using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.App.Storage;

public interface ITaskRepository
{
    Task<OrderTask?> LoadAsync(Guid id, CancellationToken cancellationToken);

    Task<OrderTask?> GetActiveAsync(CancellationToken cancellationToken);

    Task SaveAsync(OrderTask task, CancellationToken cancellationToken);

    Task<bool> TryCreateAsync(OrderTask task, CancellationToken cancellationToken);

    Task<CancelTaskResult> TryCancelAsync(Guid id, CancellationToken cancellationToken);
}

public enum CancelTaskOutcome
{
    Cancelled,
    AlreadyTerminal,
    RequiresVerification
}

public sealed record CancelTaskResult(CancelTaskOutcome Outcome, OrderTask Task);

public sealed class TaskPersistenceConflictException : InvalidOperationException
{
    public TaskPersistenceConflictException(Guid taskId, OrderTaskStatus persistedStatus, OrderTaskStatus attemptedStatus)
        : base($"Task {taskId} is already {persistedStatus}; stale state {attemptedStatus} was rejected.")
    {
    }
}

public sealed class JsonTaskRepository : ITaskRepository
{
    private const int CurrentSchemaVersion = 1;
    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true
    };

    public JsonTaskRepository(string filePath)
    {
        _filePath = filePath;
    }

    public async Task<OrderTask?> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var store = await ReadStoreAsync(cancellationToken);
            return store.Tasks.FirstOrDefault(task => task.Id == id)?.ToDomain();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<OrderTask?> GetActiveAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var active = (await ReadStoreAsync(cancellationToken)).Tasks
                .Select(task => task.ToDomain())
                .Where(task => !task.IsTerminal)
                .ToList();
            return active.Count switch
            {
                0 => null,
                1 => active[0],
                _ => throw new InvalidDataException("Task store contains more than one active task.")
            };
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(OrderTask task, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var store = await ReadStoreAsync(cancellationToken);
            var existing = store.Tasks.FirstOrDefault(stored => stored.Id == task.Id)?.ToDomain();
            if (existing?.IsTerminal == true)
            {
                if (existing.Status == task.Status)
                {
                    return;
                }

                throw new TaskPersistenceConflictException(task.Id, existing.Status, task.Status);
            }

            var tasks = store.Tasks.Where(stored => stored.Id != task.Id).ToList();
            tasks.Add(OrderTaskDocument.FromDomain(task));
            await WriteStoreAsync(new TaskStore(CurrentSchemaVersion, tasks), cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> TryCreateAsync(OrderTask task, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var store = await ReadStoreAsync(cancellationToken);
            if (store.Tasks.Select(stored => stored.ToDomain()).Any(existing => !existing.IsTerminal))
            {
                return false;
            }

            var tasks = store.Tasks.Where(stored => stored.Id != task.Id).ToList();
            tasks.Add(OrderTaskDocument.FromDomain(task));
            await WriteStoreAsync(new TaskStore(CurrentSchemaVersion, tasks), cancellationToken);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<CancelTaskResult> TryCancelAsync(Guid id, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var store = await ReadStoreAsync(cancellationToken);
            var stored = store.Tasks.FirstOrDefault(task => task.Id == id)
                ?? throw new KeyNotFoundException($"Task {id} does not exist.");
            var latest = stored.ToDomain();

            if (latest.IsTerminal)
            {
                return new CancelTaskResult(CancelTaskOutcome.AlreadyTerminal, latest);
            }

            if (latest.Status is OrderTaskStatus.Submitting or OrderTaskStatus.Verifying)
            {
                return new CancelTaskResult(CancelTaskOutcome.RequiresVerification, latest);
            }

            latest.Cancel();
            var tasks = store.Tasks.Where(task => task.Id != id).ToList();
            tasks.Add(OrderTaskDocument.FromDomain(latest));
            await WriteStoreAsync(new TaskStore(CurrentSchemaVersion, tasks), cancellationToken);
            return new CancelTaskResult(CancelTaskOutcome.Cancelled, latest);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<TaskStore> ReadStoreAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath))
        {
            return new TaskStore(CurrentSchemaVersion, []);
        }

        await using var stream = File.OpenRead(_filePath);
        var store = await JsonSerializer.DeserializeAsync<TaskStore>(stream, _jsonOptions, cancellationToken);
        if (store is null || store.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException("Unsupported or invalid task store schema.");
        }

        return store;
    }

    private async Task WriteStoreAsync(TaskStore store, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_filePath)
            ?? throw new InvalidOperationException("Task store path has no parent directory.");
        Directory.CreateDirectory(directory);
        var temporaryPath = _filePath + ".tmp";
        try
        {
            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                4096,
                FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, store, _jsonOptions, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            File.Move(temporaryPath, _filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private sealed record TaskStore(int SchemaVersion, IReadOnlyList<OrderTaskDocument> Tasks);

    private sealed record OrderTaskDocument(
        Guid Id,
        string ProductUrl,
        string ProductId,
        string SkuId,
        string SkuText,
        int Quantity,
        decimal MaximumAmount,
        string AddressSummary,
        DateTimeOffset ScheduledAt,
        DateTimeOffset Deadline,
        OrderTaskStatus Status,
        string? VerifiedOrderId,
        DateTimeOffset? VerifiedAt,
        int AttemptCount,
        string[]? BaselineOrderIds,
        ProductPropertySelectionDocument[]? PropertySelections = null,
        string? FailureReason = null)
    {
        public static OrderTaskDocument FromDomain(OrderTask task) => new(
            task.Id,
            task.ProductUrl,
            task.ProductId,
            task.SkuId,
            task.SkuText,
            task.Quantity,
            task.MaximumAmount,
            task.AddressSummary,
            task.ScheduledAt,
            task.Deadline,
            task.Status,
            task.VerifiedOrderId,
            task.VerifiedAt,
            task.AttemptCount,
            task.BaselineOrderIds.ToArray(),
            task.PropertySelections.Count == 0
                ? null
                : task.PropertySelections.Select(ProductPropertySelectionDocument.FromDomain).ToArray(),
            task.FailureReason);

        public OrderTask ToDomain() => OrderTask.Restore(
            Id,
            ProductUrl,
            ProductId,
            SkuId,
            SkuText,
            Quantity,
            MaximumAmount,
            AddressSummary,
            ScheduledAt,
            Deadline,
            Status,
            VerifiedOrderId,
            VerifiedAt,
            AttemptCount,
            BaselineOrderIds,
            PropertySelections?.Select(selection => selection.ToDomain()),
            FailureReason);
    }

    private sealed record ProductPropertySelectionDocument(
        string GroupKey,
        string GroupName,
        string OptionId,
        string OptionText)
    {
        public static ProductPropertySelectionDocument FromDomain(ProductPropertySelection selection) => new(
            selection.GroupKey,
            selection.GroupName,
            selection.OptionId,
            selection.OptionText);

        public ProductPropertySelection ToDomain() => new(GroupKey, GroupName, OptionId, OptionText);
    }
}
