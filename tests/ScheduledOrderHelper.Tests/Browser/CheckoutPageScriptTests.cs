using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class CheckoutPageScriptTests
{
    [Fact]
    public async Task PropertyEvidenceDom_JoinsScopedCheckoutAndPendingOrderPropertiesInOrder()
    {
        var root = FindRepositoryRoot();
        var startInfo = new ProcessStartInfo("node")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Browser", "run-property-evidence-dom.cjs"));
        startInfo.ArgumentList.Add(Path.Combine(root, "src", "ScheduledOrderHelper.App", "Browser", "Scripts", "checkout-page.js"));
        startInfo.ArgumentList.Add(Path.Combine(root, "src", "ScheduledOrderHelper.App", "Browser", "Scripts", "orders-page.js"));

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        Assert.True(process.ExitCode == 0, error);
        using var document = JsonDocument.Parse(output);
        var checkout = PageScriptRunner.Deserialize<CheckoutState>(document.RootElement.GetProperty("checkout").GetRawText());
        var orders = PageScriptRunner.Deserialize<IReadOnlyList<PendingOrder>>(document.RootElement.GetProperty("orders").GetRawText());
        Assert.True(checkout.Ok, checkout.Error?.Message);
        Assert.Equal("Vlog套装 / 随心换2年版", checkout.Data!.SkuText);
        var order = Assert.Single(orders.Data!);
        Assert.Equal("Vlog套装 / 随心换2年版", order.SkuText);
        Assert.DoesNotContain("错误悬浮规格", checkout.Data.SkuText);
        Assert.DoesNotContain("错误悬浮规格", order.SkuText);
    }

    [Fact]
    public async Task CheckoutDom_ExtractsVisibleFieldsAndClicksExactlyOnce()
    {
        var root = FindRepositoryRoot();
        var startInfo = new ProcessStartInfo("node")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Browser", "run-checkout-dom.cjs"));
        startInfo.ArgumentList.Add(Path.Combine(root, "src", "ScheduledOrderHelper.App", "Browser", "Scripts", "checkout-page.js"));

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        Assert.True(process.ExitCode == 0, error);
        using var document = JsonDocument.Parse(output);
        var prepared = PageScriptRunner.Deserialize<CheckoutState>(
            document.RootElement.GetProperty("prepared").GetRawText());
        var submitted = PageScriptRunner.Deserialize<SubmitResult>(
            document.RootElement.GetProperty("submitted").GetRawText());
        var unrelatedObservation = PageScriptRunner.Deserialize<SubmitResult>(
            document.RootElement.GetProperty("unrelatedObservation").GetRawText());
        var alertObservation = PageScriptRunner.Deserialize<SubmitResult>(
            document.RootElement.GetProperty("alertObservation").GetRawText());

        Assert.True(prepared.Ok);
        Assert.False(prepared.Data!.Ambiguous);
        Assert.Equal("红色", prepared.Data.SkuText);
        Assert.Equal(1, prepared.Data.Quantity);
        Assert.Equal(299m, prepared.Data.Amount);
        Assert.True(submitted.Ok);
        Assert.Equal(1, document.RootElement.GetProperty("clicks").GetInt32());
        Assert.False(unrelatedObservation.Data!.ExplicitFailure);
        Assert.True(alertObservation.Data!.ExplicitFailure);
    }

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
        var observedFailure = PageScriptRunner.Deserialize<SubmitResult>(results[3].GetRawText());

        Assert.True(prepared.Ok);
        Assert.Equal("1046554919824", prepared.Data!.ProductId);
        Assert.Equal("红色", prepared.Data.SkuText);
        Assert.Equal(1, prepared.Data.Quantity);
        Assert.Equal(299m, prepared.Data.Amount);
        Assert.Equal("上海市***路", prepared.Data.AddressSummary);
        Assert.True(submitted.Ok);
        Assert.False(submitted.Data!.ExplicitlyAccepted);
        Assert.False(duplicate.Ok);
        Assert.Equal(PageFailureKind.Ambiguous, duplicate.Error!.Kind);
        Assert.True(observedFailure.Ok);
        Assert.False(observedFailure.Data!.ExplicitFailure);
        Assert.Equal(PageFailureKind.Network, observedFailure.Data.FailureKind);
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
