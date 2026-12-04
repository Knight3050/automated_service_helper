using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class ProductPageScriptTests
{
    [Fact]
    public async Task ProductDom_EmptyLoadingShell_ReturnsTransientNavigationFailure()
    {
        var result = await RunProductDomAsync("product-empty-loading.html");

        Assert.False(result.Ok);
        Assert.Equal(PageFailureKind.Navigation, result.Error!.Kind);
    }

    [Fact]
    public async Task ProductDom_RiskControlShell_RemainsUserActionFailure()
    {
        var result = await RunProductDomAsync("product-risk-control.html");

        Assert.False(result.Ok);
        Assert.Equal(PageFailureKind.RiskControl, result.Error!.Kind);
    }

    [Fact]
    public async Task ProductDom_SplitSkuAndQuantityRootsWithoutBuyButton_RemainsReadable()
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
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Fixtures", "product-properties-split-roots-no-buy.html"));

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        Assert.True(process.ExitCode == 0, error);
        var result = PageScriptRunner.Deserialize<ProductPageState>(output);
        Assert.True(result.Ok, result.Error?.Message);
        Assert.Equal("1046554919824", result.Data!.ProductId);
        Assert.Equal("测试销售时刻分区商品", result.Data.Title);
        Assert.Equal(2, result.Data.PropertyGroups.Count);
    }

    [Fact]
    public async Task ProductDom_CurrentTmallDivControls_ReadsMainPropertyGroups()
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
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Fixtures", "product-properties-current-tmall.html"));
        startInfo.ArgumentList.Add("portal-groups");

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        Assert.True(process.ExitCode == 0, error);
        var result = PageScriptRunner.Deserialize<ProductPageState>(output);
        Assert.True(result.Ok, result.Error?.Message);
        Assert.Collection(
            result.Data!.PropertyGroups,
            color =>
            {
                Assert.Equal("颜色分类", color.Name);
                Assert.Equal(["标准套装", "Vlog套装", "标准套装 珠光白（敬请期待）"], color.Options.Select(x => x.Text));
                Assert.True(color.Options[2].Disabled);
            },
            plan =>
            {
                Assert.Equal("套餐", plan.Name);
                Assert.Equal(["官方标配", "随心换2年版"], plan.Options.Select(x => x.Text));
            });
        Assert.DoesNotContain(result.Data.PropertyGroups.SelectMany(x => x.Options), x => x.Text == "错误选项");
    }

    [Fact]
    public async Task ProductDom_ReadsIndependentGroupsFromMainRegionAndExcludesFloatingSku()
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

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        Assert.True(process.ExitCode == 0, error);
        var result = PageScriptRunner.Deserialize<ProductPageState>(output);
        Assert.True(result.Ok, result.Error?.Message);
        Assert.Collection(
            result.Data!.PropertyGroups,
            color =>
            {
                Assert.Equal("color", color.Key);
                Assert.Equal("颜色分类", color.Name);
                Assert.Collection(
                    color.Options,
                    option => Assert.Equal("standard", option.Id),
                    option => Assert.Equal("vlog", option.Id),
                    option =>
                    {
                        Assert.Equal("pearl", option.Id);
                        Assert.True(option.Disabled);
                    });
            },
            plan =>
            {
                Assert.Equal("plan", plan.Key);
                Assert.Equal("套餐", plan.Name);
                Assert.Equal(3, plan.Options.Count);
            });
        Assert.DoesNotContain(result.Data.PropertyGroups.SelectMany(group => group.Options), option => option.Id == "wrong");
    }

    [Fact]
    public async Task ProductDom_DuplicateVisibleGroupNames_ReturnsAmbiguous()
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
        startInfo.ArgumentList.Add("duplicate-name");

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        Assert.True(process.ExitCode == 0, error);
        var result = PageScriptRunner.Deserialize<ProductPageState>(output);
        Assert.False(result.Ok);
        Assert.Equal(PageFailureKind.Ambiguous, result.Error!.Kind);
    }

    [Fact]
    public async Task ProductDom_ControlTextInGroupLabel_ReturnsCleanGroupName()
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
        startInfo.ArgumentList.Add("control-text-name");

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        Assert.True(process.ExitCode == 0, error);
        var result = PageScriptRunner.Deserialize<ProductPageState>(output);
        Assert.True(result.Ok, result.Error?.Message);
        Assert.Equal("颜色分类", result.Data!.PropertyGroups[0].Name);
        Assert.Equal("color", result.Data.PropertyGroups[0].Key);
    }

    [Fact]
    public async Task ProductFixture_ReturnsProductSkuPriceAndSaleTime()
    {
        var root = FindRepositoryRoot();
        var harness = Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Browser", "run-product-script.cjs");
        var script = Path.Combine(root, "src", "ScheduledOrderHelper.App", "Browser", "Scripts", "product-page.js");
        var fixture = Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Fixtures", "product.json");
        var startInfo = new ProcessStartInfo("node")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        startInfo.ArgumentList.Add(harness);
        startInfo.ArgumentList.Add(script);
        startInfo.ArgumentList.Add(fixture);

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        Assert.True(process.ExitCode == 0, error);
        var result = PageScriptRunner.Deserialize<ProductPageState>(output);
        Assert.True(result.Ok);
        Assert.Equal("1046554919824", result.Data!.ProductId);
        Assert.Equal("测试预约商品", result.Data.Title);
        Assert.Equal(299m, result.Data.Price);
        Assert.Equal("2026-08-08 10:00 开售", result.Data.SaleTimeText);
        Assert.Equal(new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.FromHours(8)), result.Data.ParsedSaleTime);
        Assert.Collection(
            result.Data.SkuOptions,
            sku =>
            {
                Assert.Equal("sku-red", sku.Id);
                Assert.False(sku.Disabled);
                Assert.True(sku.Selected);
            },
            sku =>
            {
                Assert.Equal("sku-blue", sku.Id);
                Assert.True(sku.Disabled);
                Assert.False(sku.Selected);
            });
        Assert.False(result.Data.SoldOut);
        Assert.False(result.Data.Ambiguous);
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

    private static async Task<PageResult<ProductPageState>> RunProductDomAsync(string fixture)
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

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start Node.js.");
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        Assert.True(process.ExitCode == 0, error);
        return PageScriptRunner.Deserialize<ProductPageState>(output);
    }
}
