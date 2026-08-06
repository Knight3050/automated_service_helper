using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class CheckoutPageScriptTests
{
    [Fact]
    public async Task CheckoutFixture_PreparesFieldsAndConsumesSubmitTokenOnce()
    {
        var root = FindRepositoryRoot();
        var startInfo = new ProcessStartInfo("node")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Browser", "run-checkout-script.cjs"));
        startInfo.ArgumentList.Add(Path.Combine(root, "src", "ScheduledOrderHelper.App", "Browser", "Scripts", "checkout-page.js"));
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Fixtures", "checkout.json"));

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        Assert.True(process.ExitCode == 0, error);
        using var document = JsonDocument.Parse(output);
        var results = document.RootElement.EnumerateArray().ToArray();
        var prepared = PageScriptRunner.Deserialize<CheckoutState>(results[0].GetRawText());
        var submitted = PageScriptRunner.Deserialize<SubmitResult>(results[1].GetRawText());
        var duplicate = PageScriptRunner.Deserialize<SubmitResult>(results[2].GetRawText());

        Assert.True(prepared.Ok);
        Assert.Equal("1046554919824", prepared.Data!.ProductId);
        Assert.Equal("红色", prepared.Data.SkuText);
        Assert.Equal(1, prepared.Data.Quantity);
        Assert.Equal(299m, prepared.Data.Amount);
        Assert.Equal("上海市***路", prepared.Data.AddressSummary);
        Assert.True(submitted.Ok);
        Assert.True(submitted.Data!.ExplicitlyAccepted);
        Assert.False(duplicate.Ok);
        Assert.Equal(PageFailureKind.Ambiguous, duplicate.Error!.Kind);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ScheduledOrderHelper.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root was not found.");
    }
}
