using ScheduledOrderHelper.App.Security;

namespace ScheduledOrderHelper.Tests.Security;

public sealed class SensitiveDataRedactorTests
{
    [Fact]
    public void Redact_HeadersPhoneAndAddress_RemovesTheirSensitiveValues()
    {
        const string input = "Cookie: cna=secret-cookie\nAuthorization: Bearer secret-token\n手机 13812345678 上海市浦东新区世纪大道100号";

        var output = SensitiveDataRedactor.Redact(input);

        Assert.DoesNotContain("secret-cookie", output);
        Assert.DoesNotContain("secret-token", output);
        Assert.Contains("138****5678", output);
        Assert.DoesNotContain("13812345678", output);
        Assert.Contains("上海市***", output);
        Assert.DoesNotContain("浦东新区世纪大道100号", output);
    }

    [Fact]
    public void Redact_NonSensitiveDiagnostics_PreservesThem()
    {
        const string input = "productId=1046554919824 status=TimedOut attempts=17";

        var output = SensitiveDataRedactor.Redact(input);

        Assert.Equal(input, output);
    }
}
