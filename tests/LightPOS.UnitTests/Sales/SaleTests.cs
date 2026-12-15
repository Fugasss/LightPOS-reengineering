using LightPOS.Core.Domain;
using LightPOS.Core.Sales;
using Xunit;

namespace LightPOS.UnitTests.Sales;

public sealed class SaleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 10, 30, 0, TimeSpan.Zero);
    private static readonly User Cashier = new(2, "Cashier", "hash", Permissions.DoSale);
    private static readonly Product Water = new(1, "111", "Water", 1.50m, new Category(1, "Drinks", 0.23m));
    private static readonly Product GiftBag = new(5, "555", "Gift bag", 2.00m, null);

    private static Cart CartWith(params (Product Product, int Quantity)[] items)
    {
        var cart = new Cart();
        foreach (var (product, quantity) in items) cart.Add(product, quantity);
        return cart;
    }

    [Fact]
    public void Complete_CopiesTheLinesTimeCashierAndPayment()
    {
        var cart = CartWith((Water, 2), (GiftBag, 1));
        var payment = Payment.Cash(cart.Total, 10m);

        var sale = Sale.Complete(cart, Now, Cashier, payment);

        Assert.Equal(Now, sale.CreatedAtUtc);
        Assert.Equal((2, "Cashier"), (sale.CashierId, sale.CashierName));
        Assert.Equal(SaleStatus.Completed, sale.Status);
        Assert.Same(payment, sale.Payment);
        Assert.Equal(2, sale.Lines.Count);
        var water = sale.Lines[0];
        Assert.Equal((1, "Water", "111", 1.50m, 0.23m, 2, 3.69m),
            (water.ProductId, water.ProductName, water.Barcode, water.UnitPrice, water.TaxRate, water.Quantity, water.LineTotal));
        Assert.Equal(5.69m, sale.Total);
    }

    [Fact]
    public void Complete_DoesNotShareLinesWithTheCart()
    {
        var cart = CartWith((Water, 1));
        var sale = Sale.Complete(cart, Now, Cashier, Payment.Cash(cart.Total, 5m));

        cart.SetQuantity(Water.Id, 4);

        Assert.Equal(1, sale.Lines[0].Quantity);
    }

    [Fact]
    public void Complete_RejectsAnEmptyCart()
    {
        Assert.Throws<InvalidOperationException>(() => Sale.Complete(new Cart(), Now, Cashier, Payment.Card(1m, "ref")));
    }

    [Fact]
    public void Complete_RejectsAPaymentForAnotherAmount()
    {
        var cart = CartWith((Water, 1));

        Assert.Throws<InvalidOperationException>(() => Sale.Complete(cart, Now, Cashier, Payment.Card(cart.Total + 0.01m, "ref")));
    }

    [Fact]
    public void Complete_RequiresUtcTime()
    {
        var cart = CartWith((Water, 1));
        var local = new DateTimeOffset(2026, 12, 16, 12, 30, 0, TimeSpan.FromHours(2));

        Assert.Throws<ArgumentException>(() => Sale.Complete(cart, local, Cashier, Payment.Cash(cart.Total, 5m)));
    }

    [Fact]
    public void CashPayment_ComputesTheChange()
    {
        var payment = Payment.Cash(total: 5.69m, received: 10m);

        Assert.Equal((PaymentMethod.Cash, 5.69m, 10m, 4.31m), (payment.Method, payment.Amount, payment.Received, payment.Change));
    }

    [Fact]
    public void CashPayment_WithTheExactAmount_HasNoChange()
    {
        Assert.Equal(0m, Payment.Cash(5.69m, 5.69m).Change);
    }

    [Fact]
    public void CashPayment_BelowTheTotal_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Payment.Cash(5.69m, 5.68m));
    }

    [Fact]
    public void CardPayment_HasAReferenceAndNoChange()
    {
        var payment = Payment.Card(5.69m, "txn-1");

        Assert.Equal((PaymentMethod.Card, 5.69m, 5.69m, 0m, "txn-1"),
            (payment.Method, payment.Amount, payment.Received, payment.Change, payment.Reference));
    }

    [Fact]
    public void WithId_KeepsEverythingElse()
    {
        var cart = CartWith((Water, 1));
        var sale = Sale.Complete(cart, Now, Cashier, Payment.Cash(cart.Total, 5m));

        var stored = sale.WithId(7);

        Assert.Equal(7, stored.Id);
        Assert.Equal(sale.Lines, stored.Lines);
        Assert.Equal(sale.Total, stored.Total);
    }
}
