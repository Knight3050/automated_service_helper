using System.IO;
using System.Text;

namespace ScheduledOrderHelper.App.Storage;

public interface IDiagnosticLogger
{
    Task LogAsync(string category, string message, CancellationToken cancellationToken);
}

public sealed class NullDiagnosticLogger : IDiagnosticLogger
{
    public static NullDiagnosticLogger Instance { get; } = new();

    private NullDiagnosticLogger()
    {
    }

    public Task LogAsync(string category, string message, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}

public sealed class FileDiagnosticLogger : IDiagnosticLogger
{
    private const long MaximumFileSize = 1024 * 1024;
    private readonly string _directory;
    private readonly Func<DateTimeOffset> _timestampProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public FileDiagnosticLogger(string directory, Func<DateTimeOffset>? timestampProvider = null)
    {
        _directory = directory;
        _timestampProvider = timestampProvider ?? (() => DateTimeOffset.Now);
    }

    public async Task LogAsync(string category, string message, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(_directory);
            var timestamp = _timestampProvider();
            var path = Path.Combine(_directory, $"diagnostic-{timestamp:yyyyMMdd}.log");
            if (File.Exists(path) && new FileInfo(path).Length >= MaximumFileSize)
            {
                var archive = Path.Combine(_directory, $"diagnostic-{timestamp:yyyyMMdd-HHmmssfff}.log");
                File.Move(path, archive, overwrite: false);
            }

            var line = RedactingLogFormatter.Format(timestamp, category, message) + Environment.NewLine;
            await File.AppendAllTextAsync(path, line, Encoding.UTF8, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }
}
