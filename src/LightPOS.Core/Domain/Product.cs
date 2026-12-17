namespace LightPOS.Core.Domain;

/// <summary>A product of the catalogue. The unit price is net of tax, as in the legacy application.</summary>
public sealed record Product
{
    public Product(int id, string barcode, string name, decimal unitPrice, Category? category)
    {
        // The messages reach the user through CatalogService, so they name the field.
        if (string.IsNullOrWhiteSpace(barcode))
            throw new ArgumentException("A product needs a barcode.", nameof(barcode));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A product needs a name.", nameof(name));
        if (unitPrice <= 0m)
            throw new ArgumentOutOfRangeException(nameof(unitPrice), unitPrice, "A price must be greater than zero.");
        if (decimal.Round(unitPrice, 2) != unitPrice)
            throw new ArgumentOutOfRangeException(nameof(unitPrice), unitPrice, "A price has at most two decimals.");
        Id = id;
        Barcode = barcode.Trim();
        Name = name.Trim();
        UnitPrice = unitPrice;
        Category = category;
    }

    public int Id { get; init; }

    public string Barcode { get; }

    public string Name { get; }

    public decimal UnitPrice { get; }

    public Category? Category { get; }

    /// <summary>The tax rate of the category; a product without a category is not taxed.</summary>
    public decimal TaxRate => Category?.TaxRate ?? 0m;
}
