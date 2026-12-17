namespace LightPOS.Core.Domain;

/// <summary>A product category with its tax rate as a fraction: 0.23 means 23 %.</summary>
public sealed record Category
{
    public Category(int id, string name, decimal taxRate)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A category needs a name.", nameof(name));
        if (taxRate is < 0m or >= 1m)
            throw new ArgumentOutOfRangeException(nameof(taxRate), taxRate, "The tax rate is a fraction from 0 to below 1.");
        if (decimal.Round(taxRate, 4) != taxRate)
            throw new ArgumentOutOfRangeException(nameof(taxRate), taxRate, "A tax rate has at most four decimals (0.01 %).");
        Id = id;
        Name = name.Trim();
        TaxRate = taxRate;
    }

    public int Id { get; init; }

    public string Name { get; }

    public decimal TaxRate { get; }
}
