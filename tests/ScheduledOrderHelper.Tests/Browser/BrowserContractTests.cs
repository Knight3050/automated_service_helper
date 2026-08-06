using ScheduledOrderHelper.App.Browser;

namespace ScheduledOrderHelper.Tests.Browser;

public sealed class BrowserContractTests
{
    [Theory]
    [InlineData("https://detail.tmall.com/item.htm?id=1", true)]
    [InlineData("https://buyertrade.taobao.com/trade/itemlist/list_bought_items.htm", true)]
    [InlineData("https://login.taobao.com/member/login.jhtml", true)]
    [InlineData("http://detail.tmall.com/item.htm?id=1", false)]
    [InlineData("https://taobao.com.evil.example/item.htm?id=1", false)]
    [InlineData("https://example.com", false)]
    public void NavigationPolicy_AllowsOnlyTaobaoAndTmallHttpsPages(string input, bool expected)
    {
        Assert.Equal(expected, BrowserNavigationPolicy.IsAllowedTopLevelUri(new Uri(input)));
    }

    [Fact]
    public void Deserialize_ValidProductEnvelope_ReturnsTypedData()
    {
        const string json = """
            {"ok":true,"data":{"productId":"1046554919824","title":"测试商品","price":299.00,"soldOut":false,"skuOptions":[],"ambiguous":false},"error":null}
            """;

        var result = PageScriptRunner.Deserialize<ProductPageState>(json);

        Assert.True(result.Ok);
        Assert.NotNull(result.Data);
        Assert.Equal("1046554919824", result.Data.ProductId);
        Assert.Equal(299m, result.Data.Price);
        Assert.False(result.Data.SoldOut);
    }

    [Fact]
    public void Deserialize_ErrorEnvelope_PreservesFailureKindAndMessage()
    {
        const string json = """
            {"ok":false,"data":null,"error":{"kind":"loginRequired","message":"请先登录"}}
            """;

        var result = PageScriptRunner.Deserialize<ProductPageState>(json);

        Assert.False(result.Ok);
        Assert.Null(result.Data);
        Assert.Equal(PageFailureKind.LoginRequired, result.Error!.Kind);
        Assert.Equal("请先登录", result.Error.Message);
    }

    [Fact]
    public void Deserialize_MalformedEnvelope_ThrowsContractException()
    {
        const string json = "{\"data\":{}}";

        var error = Assert.Throws<PageContractException>(
            () => PageScriptRunner.Deserialize<ProductPageState>(json));

        Assert.Contains("envelope", error.Message, StringComparison.OrdinalIgnoreCase);
    }
}
