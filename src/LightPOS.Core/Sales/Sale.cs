using LightPOS.Core.Domain;
using LightPOS.Core.Pricing;

namespace LightPOS.Core.Sales;

public enum SaleStatus
{
    Completed,
}

/// <summary>A sold line with a snapshot of the product as it was sold (D2, D3).</summary>
public sealed record SaleLine(
    int ProductId, string ProductName, string Barcode, decimal UnitPrice, decimal TaxRate, int Quantity, decimal LineTotal);

/// <summary>A completed sale: lines, UTC time, cashier and payment (D1 to D3).</summary>
public sealed class Sale
{
    private Sale(int id, DateTimeOffset createdAtUtc, int cashierId, string cashierName,
        IReadOnlyList<SaleLine> lines, Payment payment, SaleStatus status)
    {
        Id = id;
        CreatedAtUtc = createdAtUtc;
        CashierId = cashierId;
        CashierName = cashierName;
        Lines = lines;
        Payment = payment;
        Status = status;
    }

    public int Id { get; }

    public DateTimeOffset CreatedAtUtc { get; }

    public int CashierId { get; }

    public string CashierName { get; }

    public IReadOnlyList<SaleLine> Lines { get; }

    public Payment Payment { get; }

    public SaleStatus Status { get; }

    public decimal Total => PriceCalculator.Total(Lines.Select(l => l.LineTotal));

    /// <summary>Turns a paid cart into a sale. The payment must cover exactly the cart total.</summary>
    public static Sale Complete(Cart cart, DateTimeOffset nowUtc, User cashier, Payment payment)
    {
        ArgumentNullException.ThrowIfNull(cart);
        ArgumentNullException.ThrowIfNull(cashier);
        ArgumentNullException.ThrowIfNull(payment);
        if (nowUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("The time of a sale is stored in UTC.", nameof(nowUtc));
        if (cart.IsEmpty)
            throw new InvalidOperationException("An empty cart cannot be sold.");
        if (payment.Amount != cart.Total)
            throw new InvalidOperationException($"The payment of {payment.Amount} does not match the total of {cart.Total}.");

        var lines = cart.Lines
            .Select(l => new SaleLine(l.ProductId, l.Name, l.Barcode, l.UnitPrice, l.TaxRate, l.Quantity, l.LineTotal))
            .ToList()
            .AsReadOnly();
        return new Sale(0, nowUtc, cashier.Id, cashier.UserName, lines, payment, SaleStatus.Completed);
    }

    /// <summary>Restores a stored sale; used by the data layer.</summary>
    public static Sale Restore(int id, DateTimeOffset createdAtUtc, int cashierId, string cashierName,
        IReadOnlyList<SaleLine> lines, Payment payment, SaleStatus status) =>
        new(id, createdAtUtc, cashierId, cashierName, lines, payment, status);

    public Sale WithId(int id) => new(id, CreatedAtUtc, CashierId, CashierName, Lines, Payment, Status);
}
