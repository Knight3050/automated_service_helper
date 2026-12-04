using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class AddressPageScriptTests
{
    [Fact]
    public async Task AddressList_ReturnsAllCompleteAddressesInPageOrder()
    {
        var output = await RunAsync("address-next-table.html");
        using var document = JsonDocument.Parse(output);
        var data = document.RootElement.GetProperty("result").GetProperty("data");

        Assert.True(data.TryGetProperty("addresses", out var addresses));
        Assert.Equal(2, addresses.GetArrayLength());
        Assert.Equal(
            "测试用户甲 / 138****0000 / 测试省 测试市 测试区 测试街道 / 测试路 8 号",
            addresses[0].GetString());
        Assert.Equal(
            "测试用户乙 / 139****1111 / 其他省 其他市 / 其他地址",
            addresses[1].GetString());

        var result = PageScriptRunner.Deserialize<DefaultAddressState>(
            document.RootElement.GetProperty("result").GetRawText());
        Assert.Equal(2, result.Data!.Addresses.Count);
    }

    [Fact]
    public async Task AddressList_ReturnsFirstCompleteVisibleAddressWithoutClicking()
    {
        var output = await RunAsync("address-default.html");
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var result = PageScriptRunner.Deserialize<DefaultAddressState>(root.GetProperty("result").GetRawText());

        Assert.True(result.Ok, result.Error?.Message);
        Assert.Equal("李** / 139****1111 / 北京市朝阳区 / ***路 1 号", result.Data!.Summary);
        Assert.Equal(0, root.GetProperty("clicks").GetInt32());
    }

    [Fact]
    public async Task MultipleDefaultMarkers_ReturnsDistinctAddressesInPageOrderWithoutClicking()
    {
        var output = await RunAsync("address-duplicate-default.html");
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var result = PageScriptRunner.Deserialize<DefaultAddressState>(root.GetProperty("result").GetRawText());

        Assert.True(result.Ok, result.Error?.Message);
        Assert.Equal("张** / 138****0000 / 上海市浦东新区 / ***路 8 号", result.Data!.Summary);
        Assert.Equal(
        [
            "张** / 138****0000 / 上海市浦东新区 / ***路 8 号",
            "王** / 137****2222 / 广东省深圳市 / ***街 2 号"
        ], result.Data.Addresses);
        Assert.Equal(0, root.GetProperty("clicks").GetInt32());
    }

    [Fact]
    public async Task IncompleteAddress_IsExcludedAndFirstCompleteAddressIsSelected()
    {
        var output = await RunAsync("address-first-incomplete.html");
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var result = PageScriptRunner.Deserialize<DefaultAddressState>(root.GetProperty("result").GetRawText());

        Assert.True(result.Ok, result.Error?.Message);
        Assert.Equal("第二位用户 / 138****0000 / 上海市浦东新区 / ***路 8 号", result.Data!.Summary);
        Assert.Single(result.Data.Addresses);
        Assert.Equal(0, root.GetProperty("clicks").GetInt32());
    }

    [Fact]
    public async Task NextTableAddressList_SkipsHeaderAndReturnsFirstDataRowColumns()
    {
        var output = await RunAsync("address-next-table.html");
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var result = PageScriptRunner.Deserialize<DefaultAddressState>(root.GetProperty("result").GetRawText());

        Assert.True(result.Ok, result.Error?.Message);
        Assert.Equal(
            "测试用户甲 / 138****0000 / 测试省 测试市 测试区 测试街道 / 测试路 8 号",
            result.Data!.Summary);
        Assert.DoesNotContain("默认", result.Data.Summary);
        Assert.DoesNotContain("000000", result.Data.Summary);
        Assert.DoesNotContain("修改", result.Data.Summary);
        Assert.Equal(0, root.GetProperty("clicks").GetInt32());
    }

    [Theory]
    [InlineData("https://login.taobao.com/havanaone/login/login.htm")]
    [InlineData("https://passport.taobao.com/havanaone/login/continue.htm")]
    public async Task LoginRedirect_ReturnsLoginRequiredWithoutClicking(string loginUrl)
    {
        var output = await RunAsync(
            "address-none.html",
            loginUrl);
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        var result = PageScriptRunner.Deserialize<DefaultAddressState>(root.GetProperty("result").GetRawText());

        Assert.False(result.Ok);
        Assert.Equal(PageFailureKind.LoginRequired, result.Error!.Kind);
        Assert.Contains("请在右侧完成地址页登录", result.Error.Message);
        Assert.Equal(0, root.GetProperty("clicks").GetInt32());
    }

    private static async Task<string> RunAsync(string fixture, string? url = null)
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
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Browser", "run-address-dom.cjs"));
        startInfo.ArgumentList.Add(Path.Combine(root, "src", "ScheduledOrderHelper.App", "Browser", "Scripts", "address-page.js"));
        startInfo.ArgumentList.Add(Path.Combine(root, "tests", "ScheduledOrderHelper.Tests", "Fixtures", fixture));
        if (url is not null)
        {
            startInfo.ArgumentList.Add(url);
        }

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
