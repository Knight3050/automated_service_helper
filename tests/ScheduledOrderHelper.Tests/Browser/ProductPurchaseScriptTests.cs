using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class ProductPurchaseScriptTests
{
    [Fact]
    public async Task BeginPurchase_ClickedOptionWhoseReactStateIsDelayed_ReturnsWaitingResult()
    {
        var output = await RunDynamicFixtureAsync("purchase-delayed-selection");
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var result = PageScriptRunner.Deserialize<PurchaseStartResult>(
            root.GetProperty("result").GetRawText());

        Assert.True(result.Ok, result.Error?.Message);
        Assert.False(result.Data!.Clicked);
        Assert.Equal(
            "selectionUpdating",
            root.GetProperty("result").GetProperty("data").GetProperty("waitReason").GetString());
        Assert.Equal(["vlog"], root.GetProperty("clickOrder").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal(0, root.GetProperty("purchaseClicks").GetInt32());
    }

    [Fact]
    public async Task BeginPurchase_ClickedTargetsWithoutReadableSelectedMarker_ProgressesOnSamePage()
    {
        var output = await RunDynamicFixtureAsync("purchase-unmarked-selection");
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var results = root.GetProperty("results").EnumerateArray()
            .Select(value => PageScriptRunner.Deserialize<PurchaseStartResult>(value.GetRawText()))
            .ToArray();

        Assert.All(results, result => Assert.True(result.Ok, result.Error?.Message));
        Assert.False(results[0].Data!.Clicked);
        Assert.False(results[1].Data!.Clicked);
        Assert.True(results[2].Data!.Clicked);
        Assert.Equal(["vlog", "care-2"], root.GetProperty("clickOrder").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal(1, root.GetProperty("purchaseClicks").GetInt32());
    }


    [Fact]
    public async Task BeginPurchase_TargetAvailableBeforeBuyButtonAppears_ReturnsWaitingResult()
    {
        var output = await RunDynamicFixtureAsync(
            "purchase-no-button",
            "product-properties-split-roots-no-buy.html");
        using var document = JsonDocument.Parse(output);
        var result = PageScriptRunner.Deserialize<PurchaseStartResult>(
            document.RootElement.GetProperty("result").GetRawText());

        Assert.True(result.Ok, result.Error?.Message);
        Assert.False(result.Data!.Clicked);
        Assert.Equal(2, result.Data.SelectedProperties.Count);
        Assert.Equal(
            "buyButtonUnavailable",
            document.RootElement.GetProperty("result").GetProperty("data").GetProperty("waitReason").GetString());
    }

    [Fact]
    public async Task BeginPurchase_NestedCampaignAction_ClicksOnlyMainPurchaseAction()
    {
        var output = await RunDynamicFixtureAsync("purchase-nested-campaign-action");
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var result = PageScriptRunner.Deserialize<PurchaseStartResult>(
            root.GetProperty("result").GetRawText());

        Assert.True(result.Ok, result.Error?.Message);
        Assert.True(result.Data!.Clicked);
        Assert.Equal(1, root.GetProperty("campaignClicks").GetInt32());
        Assert.Equal(0, root.GetProperty("cartClicks").GetInt32());
        Assert.Equal(0, root.GetProperty("disabledClicks").GetInt32());
        Assert.Equal(0, root.GetProperty("floatingClicks").GetInt32());
    }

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
        Assert.Equal(
            "optionUnavailable",
            root.GetProperty("result").GetProperty("data").GetProperty("waitReason").GetString());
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

    [Fact]
    public async Task BeginPurchase_LegacyTargetAvailableBeforeBuyButtonAppears_ReturnsWaitingResult()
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
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Fixtures", "product-no-buy.json"));
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Fixtures", "product-purchase-action.json"));

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        Assert.True(process.ExitCode == 0, error);
        var result = PageScriptRunner.Deserialize<PurchaseStartResult>(output);
        Assert.True(result.Ok, result.Error?.Message);
        Assert.False(result.Data!.Clicked);
        Assert.Equal("sku-red", result.Data.SelectedSkuId);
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

    private static async Task<string> RunDynamicFixtureAsync(
        string mode,
        string fixture = "product-properties-main-region.html")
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
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Fixtures", fixture));
        startInfo.ArgumentList.Add(mode);

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        Assert.True(process.ExitCode == 0, error);
        return output;
    }
}
