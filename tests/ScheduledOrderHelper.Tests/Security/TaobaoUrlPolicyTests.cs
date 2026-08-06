using ScheduledOrderHelper.App.Security;

namespace ScheduledOrderHelper.Tests.Security;

public sealed class TaobaoUrlPolicyTests
{
    [Theory]
    [InlineData("https://detail.tmall.com/item.htm?id=1046554919824", "1046554919824")]
    [InlineData("https://item.taobao.com/item.htm?id=123456", "123456")]
    [InlineData("https://detail.tmall.com/item.htm?id=42，", "42")]
    public void TryNormalize_KnownHttpsProductLink_ReturnsProductId(string input, string expectedId)
    {
        var accepted = TaobaoUrlPolicy.TryNormalize(input, out var result, out var error);

        Assert.True(accepted, error);
        Assert.NotNull(result);
        Assert.Equal(expectedId, result.ProductId);
        Assert.Equal("https", result.Uri.Scheme);
        Assert.Empty(result.Uri.Fragment);
    }

    [Theory]
    [InlineData("http://detail.tmall.com/item.htm?id=1")]
    [InlineData("https://detail.tmall.com.evil.example/item.htm?id=1")]
    [InlineData("https://evil.example/?id=1")]
    [InlineData("https://detail.tmall.com/item.htm")]
    [InlineData("https://detail.tmall.com/item.htm?id=abc")]
    [InlineData("javascript:alert(1)")]
    public void TryNormalize_UnsafeOrIncompleteLink_RejectsIt(string input)
    {
        var accepted = TaobaoUrlPolicy.TryNormalize(input, out var result, out var error);

        Assert.False(accepted);
        Assert.Null(result);
        Assert.NotEmpty(error);
    }
}
