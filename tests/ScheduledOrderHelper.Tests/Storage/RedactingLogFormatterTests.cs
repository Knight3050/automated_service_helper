using ScheduledOrderHelper.App.Storage;

namespace ScheduledOrderHelper.Tests.Storage;

public sealed class RedactingLogFormatterTests
{
    [Fact]
    public void Format_SensitiveMessage_EmitsCategoryWithoutSecret()
    {
        var output = RedactingLogFormatter.Format(
            new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero),
            "Browser",
            "Authorization: Bearer secret-token");

        Assert.Equal("2026-08-08T02:00:00.0000000+00:00 [Browser] Authorization: [REDACTED]", output);
        Assert.DoesNotContain("secret-token", output);
    }

    [Fact]
    public async Task FileDiagnosticLogger_WritesRedactedDailyLog()
    {
        var directory = Directory.CreateTempSubdirectory("diagnostic-log-tests-");
        try
        {
            var timestamp = new DateTimeOffset(2026, 8, 8, 2, 0, 0, TimeSpan.Zero);
            var logger = new FileDiagnosticLogger(directory.FullName, () => timestamp);

            await logger.LogAsync(
                "Browser",
                "Cookie: cna=secret; 手机 13812345678",
                CancellationToken.None);

            var path = Assert.Single(Directory.GetFiles(directory.FullName, "*.log"));
            var content = await File.ReadAllTextAsync(path);
            Assert.Contains("[Browser]", content);
            Assert.DoesNotContain("secret", content);
            Assert.DoesNotContain("13812345678", content);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
