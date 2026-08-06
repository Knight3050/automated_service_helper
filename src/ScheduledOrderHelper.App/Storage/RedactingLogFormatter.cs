using ScheduledOrderHelper.App.Security;

namespace ScheduledOrderHelper.App.Storage;

public static class RedactingLogFormatter
{
    public static string Format(DateTimeOffset timestamp, string category, string message) =>
        $"{timestamp:O} [{category}] {SensitiveDataRedactor.Redact(message)}";
}
