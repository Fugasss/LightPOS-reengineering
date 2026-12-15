using LightPOS.Core.Domain;
using LightPOS.Core.Sales;
using LightPOS.Data.Entities;

namespace LightPOS.Data.Repositories;

internal static class Mapping
{
    public static User ToDomain(this UserEntity e) => new(e.Id, e.UserName, e.PasswordHash, (Permissions)e.Permissions, e.IsActive);

    public static void CopyTo(this User u, UserEntity e)
    {
        e.UserName = u.UserName;
        e.PasswordHash = u.PasswordHash;
        e.Permissions = (int)u.Permissions;
        e.IsActive = u.IsActive;
    }

    public static Category ToDomain(this CategoryEntity e) => new(e.Id, e.Name, Units.FromBasisPoints(e.TaxRateBasisPoints));

    public static void CopyTo(this Category c, CategoryEntity e)
    {
        e.Name = c.Name;
        e.TaxRateBasisPoints = Units.ToBasisPoints(c.TaxRate);
    }

    public static Product ToDomain(this ProductEntity e) =>
        new(e.Id, e.Barcode, e.Name, Units.FromCents(e.UnitPriceCents), e.Category?.ToDomain());

    public static void CopyTo(this Product p, ProductEntity e)
    {
        e.Barcode = p.Barcode;
        e.Name = p.Name;
        e.UnitPriceCents = Units.ToCents(p.UnitPrice);
        e.CategoryId = p.Category?.Id;
    }

    public static SaleEntity ToEntity(this Sale s) => new()
    {
        CreatedAtUtcMs = Units.ToUnixMs(s.CreatedAtUtc),
        CashierId = s.CashierId,
        CashierName = s.CashierName,
        PaymentMethod = (int)s.Payment.Method,
        AmountCents = Units.ToCents(s.Payment.Amount),
        ReceivedCents = Units.ToCents(s.Payment.Received),
        ChangeCents = Units.ToCents(s.Payment.Change),
        PaymentReference = s.Payment.Reference,
        Status = (int)s.Status,
        TotalCents = Units.ToCents(s.Total),
        Lines = s.Lines.Select((l, i) => new SaleLineEntity
        {
            Position = i + 1,
            ProductId = l.ProductId,
            ProductName = l.ProductName,
            Barcode = l.Barcode,
            UnitPriceCents = Units.ToCents(l.UnitPrice),
            TaxRateBasisPoints = Units.ToBasisPoints(l.TaxRate),
            Quantity = l.Quantity,
            LineTotalCents = Units.ToCents(l.LineTotal),
        }).ToList(),
    };

    public static Sale ToDomain(this SaleEntity e) => Sale.Restore(
        e.Id,
        Units.FromUnixMs(e.CreatedAtUtcMs),
        e.CashierId,
        e.CashierName,
        e.Lines.OrderBy(l => l.Position)
            .Select(l => new SaleLine(l.ProductId, l.ProductName, l.Barcode, Units.FromCents(l.UnitPriceCents),
                Units.FromBasisPoints(l.TaxRateBasisPoints), l.Quantity, Units.FromCents(l.LineTotalCents)))
            .ToList()
            .AsReadOnly(),
        new Payment((PaymentMethod)e.PaymentMethod, Units.FromCents(e.AmountCents), Units.FromCents(e.ReceivedCents),
            Units.FromCents(e.ChangeCents), e.PaymentReference),
        (SaleStatus)e.Status);

    public static AuditEntry ToDomain(this AuditEntryEntity e) =>
        new(Units.FromUnixMs(e.TimestampUtcMs), e.UserId, Enum.Parse<AuditAction>(e.Action), e.Description);
}
