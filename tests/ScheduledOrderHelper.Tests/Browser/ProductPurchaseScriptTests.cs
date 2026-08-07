using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class ProductPurchaseScriptTests
{
    [Fact]
    public async Task BeginPurchase_DisabledDynamicTargetWaitsWithoutClickingAlternativeOrPurchase()
    {
        var output = await RunDynamicFixtureAsync("purchase-disabled");
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var result = PageScriptRunner.Deserialize<PurchaseStartResult>(root.GetProperty("result").GetRawText());

        Assert.True(result.Ok, result.Error?.Message);
        Assert.False(result.Data!.Clicked);
        Assert.Empty(result.Data.SelectedProperties);
        Assert.Equal(0, root.GetProperty("optionClicks").GetInt32());
        Assert.Equal(0, root.GetProperty("purchaseClicks").GetInt32());
        Assert.Equal(0, root.GetProperty("floatingClicks").GetInt32());
    }

    [Fact]
    public async Task BeginPurchase_DynamicPathRereadsAfterEachClickAndUsesOnlyMainRegion()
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
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Browser", "run-product-properties-dom.cjs"));
        startInfo.ArgumentList.Add(Path.Combine(root, "src", "ScheduledOrderHelper.App", "Browser", "Scripts", "product-page.js"));
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Fixtures", "product-properties-main-region.html"));
        startInfo.ArgumentList.Add("purchase-sequential");

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        Assert.True(process.ExitCode == 0, error);
        using var document = JsonDocument.Parse(output);
        var rootElement = document.RootElement;
        var result = PageScriptRunner.Deserialize<PurchaseStartResult>(rootElement.GetProperty("result").GetRawText());
        Assert.True(result.Ok, result.Error?.Message);
        Assert.Equal(["vlog", "care-2"], rootElement.GetProperty("clickOrder").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(1, rootElement.GetProperty("purchaseClicks").GetInt32());
        Assert.Equal(0, rootElement.GetProperty("floatingClicks").GetInt32());
        Assert.Equal(
        [
            new ProductPropertySelection("color", "颜色分类", "vlog", "Vlog套装"),
            new ProductPropertySelection("plan", "套餐", "care-2", "随心换2年版")
        ], result.Data!.SelectedProperties);
    }

    [Fact]
    public async Task BeginPurchase_ExactEnabledSku_ReturnsOneClickedPurchaseAction()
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
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Browser", "run-product-script.cjs"));
        startInfo.ArgumentList.Add(Path.Combine(root, "src", "ScheduledOrderHelper.App", "Browser", "Scripts", "product-page.js"));
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Fixtures", "product.json"));
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Fixtures", "product-purchase-action.json"));

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        Assert.True(process.ExitCode == 0, error);
        var result = PageScriptRunner.Deserialize<PurchaseStartResult>(output);
        Assert.True(result.Ok);
        Assert.True(result.Data!.Clicked);
        Assert.Equal("sku-red", result.Data.SelectedSkuId);
        Assert.Equal(1, result.Data.Quantity);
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

    private static async Task<string> RunDynamicFixtureAsync(string mode)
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
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Browser", "run-product-properties-dom.cjs"));
        startInfo.ArgumentList.Add(Path.Combine(root, "src", "ScheduledOrderHelper.App", "Browser", "Scripts", "product-page.js"));
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Fixtures", "product-properties-main-region.html"));
        startInfo.ArgumentList.Add(mode);

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        Assert.True(process.ExitCode == 0, error);
        return output;
    }
}
