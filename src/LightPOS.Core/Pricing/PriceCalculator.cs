using LightPOS.Core.Domain;

namespace LightPOS.Core.Pricing;

/// <summary>
/// The only place where prices are computed. Each line is the unit price plus tax, times the
/// quantity, rounded to two decimals with the midpoint away from zero; a total is the sum of the
/// rounded lines.
/// </summary>
public static class PriceCalculator
{
    public static decimal LineTotal(decimal unitPrice, decimal taxRate, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);
        return Math.Round(unitPrice * (1m + taxRate) * quantity, 2, MidpointRounding.AwayFromZero);
    }

    public static decimal LineTotal(Product product, int quantity)
    {
        ArgumentNullException.ThrowIfNull(product);
        return LineTotal(product.UnitPrice, product.TaxRate, quantity);
    }

    public static decimal Total(IEnumerable<decimal> roundedLineTotals) => roundedLineTotals.Sum();
}
