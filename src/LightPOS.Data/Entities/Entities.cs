namespace LightPOS.Data.Entities;

// Persistence shapes, separate from the domain types of Core. Money is in integer cents and tax
// rates in basis points (1 % = 100), times are Unix milliseconds in UTC (ADR 004).

internal sealed class UserEntity
{
    public int Id { get; set; }

    public required string UserName { get; set; }

    public required string PasswordHash { get; set; }

    public int Permissions { get; set; }

    public bool IsActive { get; set; }
}

internal sealed class CategoryEntity
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public int TaxRateBasisPoints { get; set; }
}

internal sealed class ProductEntity
{
    public int Id { get; set; }

    public required string Barcode { get; set; }

    public required string Name { get; set; }

    public long UnitPriceCents { get; set; }

    public int? CategoryId { get; set; }

    public CategoryEntity? Category { get; set; }
}

internal sealed class SaleEntity
{
    public int Id { get; set; }

    public long CreatedAtUtcMs { get; set; }

    public int CashierId { get; set; }

    public required string CashierName { get; set; }

    public int PaymentMethod { get; set; }

    public long AmountCents { get; set; }

    public long ReceivedCents { get; set; }

    public long ChangeCents { get; set; }

    public string? PaymentReference { get; set; }

    public int Status { get; set; }

    public long TotalCents { get; set; }

    public List<SaleLineEntity> Lines { get; set; } = [];
}

internal sealed class SaleLineEntity
{
    public int Id { get; set; }

    public int SaleId { get; set; }

    public int Position { get; set; }

    // A snapshot: no foreign key, so that a sold product can later be changed or removed.
    public int ProductId { get; set; }

    public required string ProductName { get; set; }

    public required string Barcode { get; set; }

    public long UnitPriceCents { get; set; }

    public int TaxRateBasisPoints { get; set; }

    public int Quantity { get; set; }

    public long LineTotalCents { get; set; }
}

internal sealed class AuditEntryEntity
{
    public long Id { get; set; }

    public long TimestampUtcMs { get; set; }

    public int? UserId { get; set; }

    public required string Action { get; set; }

    public required string Description { get; set; }
}
