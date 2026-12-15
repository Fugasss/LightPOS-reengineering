using LightPOS.Core.Domain;
using LightPOS.Core.Pricing;

namespace LightPOS.Core.Sales;

/// <summary>A line of the cart: a snapshot of the product when it was added, and a quantity.</summary>
public sealed record CartLine(int ProductId, string Barcode, string Name, decimal UnitPrice, decimal TaxRate, int Quantity)
{
    public decimal LineTotal => PriceCalculator.LineTotal(UnitPrice, TaxRate, Quantity);
}

/// <summary>
/// The products a cashier is selling. Lines are immutable snapshots, so a cart never shares a
/// mutable object with the catalogue (unlike the legacy sale, which stored the quantity on the
/// catalogue product, D3).
/// </summary>
public sealed class Cart
{
    private readonly List<CartLine> _lines = [];

    public IReadOnlyList<CartLine> Lines => _lines.AsReadOnly();

    public bool IsEmpty => _lines.Count == 0;

    public decimal Total => PriceCalculator.Total(_lines.Select(l => l.LineTotal));

    public void Add(Product product, int quantity = 1)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);
        var index = IndexOf(product.Id);
        if (index >= 0)
            _lines[index] = _lines[index] with { Quantity = _lines[index].Quantity + quantity };
        else
            _lines.Add(new CartLine(product.Id, product.Barcode, product.Name, product.UnitPrice, product.TaxRate, quantity));
    }

    public void SetQuantity(int productId, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);
        var index = IndexOf(productId);
        if (index < 0) throw new InvalidOperationException($"Product {productId} is not in the cart.");
        _lines[index] = _lines[index] with { Quantity = quantity };
    }

    public void Remove(int productId) => _lines.RemoveAll(l => l.ProductId == productId);

    public void Clear() => _lines.Clear();

    private int IndexOf(int productId) => _lines.FindIndex(l => l.ProductId == productId);
}
