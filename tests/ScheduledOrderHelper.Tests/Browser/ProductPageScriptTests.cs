using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class ProductPageScriptTests
{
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
}
