using System.Globalization;
using ScheduledOrderHelper.App.Domain;

namespace ScheduledOrderHelper.Tests.Domain;

public sealed class OrderAmountCalculatorTests
{
    [Theory]
    [InlineData("299.50", 2, "599.00")]
    [InlineData("0.01", 3, "0.03")]
    public void TryCreate_ValidDecimalPriceAndQuantity_ReturnsExactProduct(
        string unitPrice,
        int quantity,
        string expected)
    {
        var success = OrderAmountCalculation.TryCreate(
            decimal.Parse(unitPrice, CultureInfo.InvariantCulture),
            quantity,
            out var amount);

        Assert.True(success);
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), amount);
    }

    [Theory]
    [InlineData("0", 1)]
    [InlineData("-1", 1)]
    [InlineData("1", 0)]
    [InlineData("1", -1)]
    public void TryCreate_NonPositiveInput_ReturnsFalse(string unitPrice, int quantity)
    {
        var success = OrderAmountCalculation.TryCreate(
            decimal.Parse(unitPrice, CultureInfo.InvariantCulture),
            quantity,
            out var amount);

        Assert.False(success);
        Assert.Equal(0m, amount);
    }

    [Fact]
    public void TryCreate_Overflow_ReturnsFalse()
    {
        var success = OrderAmountCalculation.TryCreate(decimal.MaxValue, 2, out var amount);

        Assert.False(success);
        Assert.Equal(0m, amount);
    }
}
