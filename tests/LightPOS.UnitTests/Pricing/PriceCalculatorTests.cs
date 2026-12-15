using LightPOS.Core.Domain;
using LightPOS.Core.Pricing;
using Xunit;

namespace LightPOS.UnitTests.Pricing;

public sealed class PriceCalculatorTests
{
    [Theory]
    [InlineData(1.50, 0.23, 2, 3.69)]
    [InlineData(0.45, 0.06, 3, 1.43)] // 1.431 rounds down
    [InlineData(3.99, 0.23, 1, 4.91)] // 4.9077 rounds up
    [InlineData(2.00, 0, 3, 6.00)]
    [InlineData(0.10, 0.25, 1, 0.13)] // 0.125, midpoint away from zero
    [InlineData(0.30, 0.25, 1, 0.38)] // 0.375, midpoint away from zero
    public void LineTotal_AddsTaxMultipliesAndRoundsToCents(decimal unitPrice, decimal taxRate, int quantity, decimal expected)
    {
        Assert.Equal(expected, PriceCalculator.LineTotal(unitPrice, taxRate, quantity));
    }

    [Fact]
    public void LineTotal_OfAProductWithoutCategory_IsItsPriceTimesQuantity()
    {
        // F4: the legacy code priced such a product at 1, whatever its price.
        var giftBag = new Product(5, "555", "Gift bag", 2.00m, category: null);

        Assert.Equal(6.00m, PriceCalculator.LineTotal(giftBag, 3));
    }

    [Fact]
    public void Total_IsTheSumOfTheRoundedLines()
    {
        // Each line is 0.125 and rounds to 0.13, so the total is 0.26. Rounding the unrounded
        // sum (0.25) instead would give 0.25.
        var lines = new[] { (0.10m, 0.25m, 1), (0.10m, 0.25m, 1) };

        Assert.Equal(0.26m, PriceCalculator.Total(lines.Select(l => PriceCalculator.LineTotal(l.Item1, l.Item2, l.Item3))));
    }

    [Fact]
    public void Total_OfNoLines_IsZero()
    {
        Assert.Equal(0m, PriceCalculator.Total([]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void LineTotal_RejectsAQuantityBelowOne(int quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PriceCalculator.LineTotal(1m, 0m, quantity));
    }
}
