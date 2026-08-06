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
}
