using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class DomScriptIntegrationTests
{
    [Fact]
    public async Task ProductAndOrdersScripts_UseActualDomSelectors()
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
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Browser", "run-page-dom.cjs"));
        startInfo.ArgumentList.Add(Path.Combine(root, "src", "ScheduledOrderHelper.App", "Browser", "Scripts", "product-page.js"));
        startInfo.ArgumentList.Add(Path.Combine(root, "src", "ScheduledOrderHelper.App", "Browser", "Scripts", "orders-page.js"));

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        Assert.True(process.ExitCode == 0, error);
        using var document = JsonDocument.Parse(output);
        var purchase = PageScriptRunner.Deserialize<PurchaseStartResult>(
            document.RootElement.GetProperty("purchase").GetRawText());
        var orders = PageScriptRunner.Deserialize<IReadOnlyList<PendingOrder>>(
            document.RootElement.GetProperty("orders").GetRawText());

        Assert.True(purchase.Ok);
        Assert.Equal(1, document.RootElement.GetProperty("purchaseClicks").GetInt32());
        Assert.True(orders.Ok);
        var order = Assert.Single(orders.Data!);
        Assert.Equal("90001", order.OrderId);
        Assert.Equal("sku-red", order.SkuId);
        Assert.Equal("红色", order.SkuText);
        Assert.Equal(1, order.Quantity);
        Assert.Equal(299m, order.Amount);
        Assert.NotNull(order.CreatedAt);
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
