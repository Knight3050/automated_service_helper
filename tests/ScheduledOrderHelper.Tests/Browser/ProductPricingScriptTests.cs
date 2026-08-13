using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class ProductPricingScriptTests
{
    [Fact]
    public async Task ResolvePrice_ExactEnabledPath_ReturnsPriceWithoutPurchaseClick()
    {
        var output = await RunAsync("pricing-exact");
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var result = PageScriptRunner.Deserialize<ProductPriceResult>(root.GetProperty("result").GetRawText());

        Assert.True(result.Ok, result.Error?.Message);
        Assert.Equal(399m, result.Data!.UnitPrice);
        Assert.Equal(
        [
            new ProductPropertySelection("color", "颜色分类", "vlog", "Vlog套装"),
            new ProductPropertySelection("plan", "套餐", "care-2", "随心换2年版")
        ], result.Data.SelectedProperties);
        Assert.Equal(["vlog", "care-2"], root.GetProperty("clickOrder").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(0, root.GetProperty("purchaseClicks").GetInt32());
        Assert.Equal(0, root.GetProperty("floatingClicks").GetInt32());
    }

    [Fact]
    public async Task ResolvePrice_MultipleVisiblePrices_ReturnsAmbiguousWithoutPurchaseClick()
    {
        var output = await RunAsync("pricing-ambiguous");
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var result = PageScriptRunner.Deserialize<ProductPriceResult>(root.GetProperty("result").GetRawText());

        Assert.False(result.Ok);
        Assert.Equal(PageFailureKind.Ambiguous, result.Error!.Kind);
        Assert.Equal(0, root.GetProperty("purchaseClicks").GetInt32());
        Assert.Equal(0, root.GetProperty("floatingClicks").GetInt32());
    }

    [Fact]
    public async Task ResolvePrice_CurrentAndStruckOriginalPrice_ReturnsCurrentPrice()
    {
        var output = await RunAsync("pricing-current-and-original");
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var result = PageScriptRunner.Deserialize<ProductPriceResult>(root.GetProperty("result").GetRawText());

        Assert.True(result.Ok, result.Error?.Message);
        Assert.Equal(399m, result.Data!.UnitPrice);
        Assert.Equal(0, root.GetProperty("purchaseClicks").GetInt32());
        Assert.Equal(0, root.GetProperty("floatingClicks").GetInt32());
    }

    [Theory]
    [InlineData("pricing-split-starting")]
    [InlineData("pricing-nested-duplicate")]
    [InlineData("pricing-below-property")]
    [InlineData("pricing-sibling-region")]
    public async Task ResolvePrice_MainSplitPriceCandidates_ReturnsMainPriceWithoutPurchaseClick(string mode)
    {
        var output = await RunAsync(mode);
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var result = PageScriptRunner.Deserialize<ProductPriceResult>(root.GetProperty("result").GetRawText());

        Assert.True(result.Ok, result.Error?.Message);
        Assert.Equal(3799m, result.Data!.UnitPrice);
        Assert.True(result.Data.IsStartingPrice);
        Assert.Equal(0, root.GetProperty("purchaseClicks").GetInt32());
        Assert.Equal(0, root.GetProperty("floatingClicks").GetInt32());
    }

    [Fact]
    public async Task ResolvePrice_TwoDifferentMainPricesAboveProperties_RemainsAmbiguous()
    {
        var output = await RunAsync("pricing-two-main");
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var result = PageScriptRunner.Deserialize<ProductPriceResult>(root.GetProperty("result").GetRawText());

        Assert.False(result.Ok);
        Assert.Equal(PageFailureKind.Ambiguous, result.Error!.Kind);
        Assert.Equal(0, root.GetProperty("purchaseClicks").GetInt32());
        Assert.Equal(0, root.GetProperty("floatingClicks").GetInt32());
    }

    [Fact]
    public async Task ResolvePrice_DisabledTarget_ReturnsAmbiguousWithoutAnyClick()
    {
        var output = await RunAsync("pricing-disabled");
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var result = PageScriptRunner.Deserialize<ProductPriceResult>(root.GetProperty("result").GetRawText());

        Assert.False(result.Ok);
        Assert.Equal(PageFailureKind.Ambiguous, result.Error!.Kind);
        Assert.Empty(root.GetProperty("clickOrder").EnumerateArray());
        Assert.Equal(0, root.GetProperty("purchaseClicks").GetInt32());
        Assert.Equal(0, root.GetProperty("floatingClicks").GetInt32());
    }

    private static async Task<string> RunAsync(string mode)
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
