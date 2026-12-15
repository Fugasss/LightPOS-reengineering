using LightPOS.Core.Domain;
using LightPOS.Core.Sales;
using Xunit;

namespace LightPOS.UnitTests.Sales;

public sealed class CartTests
{
    private static readonly Category Drinks = new(1, "Drinks", 0.23m);
    private static readonly Product Water = new(1, "111", "Water", 1.50m, Drinks);
    private static readonly Product Roll = new(3, "333", "Bread roll", 0.45m, new Category(2, "Bakery", 0.06m));

    [Fact]
    public void NewCart_IsEmptyWithZeroTotal()
    {
        var cart = new Cart();

        Assert.True(cart.IsEmpty);
        Assert.Equal(0m, cart.Total);
    }

    [Fact]
    public void Add_KeepsASnapshotOfTheProduct()
    {
        var cart = new Cart();

        cart.Add(Water, 2);

        var line = Assert.Single(cart.Lines);
        Assert.Equal((1, "111", "Water", 1.50m, 0.23m, 2), (line.ProductId, line.Barcode, line.Name, line.UnitPrice, line.TaxRate, line.Quantity));
        Assert.Equal(3.69m, line.LineTotal);
    }

    [Fact]
    public void Add_TheSameProductAgain_IncreasesItsQuantity()
    {
        var cart = new Cart();

        cart.Add(Water);
        cart.Add(Water, 2);

        Assert.Equal(3, Assert.Single(cart.Lines).Quantity);
    }

    [Fact]
    public void Total_IsTheSumOfTheRoundedLines()
    {
        var cart = new Cart();
        cart.Add(Water, 2);
        cart.Add(Roll, 3);

        // 3.69 + 1.43 (1.431 rounded); the legacy total was the unrounded 5.121.
        Assert.Equal(5.12m, cart.Total);
    }

    [Fact]
    public void CartLine_HoldsValuesNotTheCatalogueProduct()
    {
        // The rule "cart items never share a mutable object with the product catalogue".
        Assert.DoesNotContain(typeof(CartLine).GetProperties(), p => p.PropertyType == typeof(Product) || p.PropertyType == typeof(Category));
    }

    [Fact]
    public void SetQuantity_ReplacesTheQuantity()
    {
        var cart = new Cart();
        cart.Add(Water);

        cart.SetQuantity(Water.Id, 5);

        Assert.Equal(5, cart.Lines[0].Quantity);
        Assert.Equal(9.23m, cart.Total); // 1.845 * 5 = 9.225, midpoint away from zero
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void QuantityBelowOne_IsRejected(int quantity)
    {
        var cart = new Cart();
        cart.Add(Water);

        Assert.Throws<ArgumentOutOfRangeException>(() => cart.Add(Roll, quantity));
        Assert.Throws<ArgumentOutOfRangeException>(() => cart.SetQuantity(Water.Id, quantity));
        Assert.Single(cart.Lines);
    }

    [Fact]
    public void SetQuantity_OfAProductNotInTheCart_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => new Cart().SetQuantity(42, 1));
    }

    [Fact]
    public void Remove_AndClear_EmptyTheCart()
    {
        var cart = new Cart();
        cart.Add(Water);
        cart.Add(Roll);

        cart.Remove(Water.Id);
        Assert.Equal(Roll.Id, Assert.Single(cart.Lines).ProductId);

        cart.Clear();
        Assert.True(cart.IsEmpty);
    }

    [Fact]
    public void Lines_CannotBeChangedFromOutside()
    {
        var cart = new Cart();
        cart.Add(Water);

        Assert.False(cart.Lines is List<CartLine>);
    }
}
