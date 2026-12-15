using LightPOS.Core.Abstractions;
using LightPOS.Core.Application;
using LightPOS.Core.Domain;
using LightPOS.Core.Sales;
using LightPOS.UnitTests.Fakes;
using Xunit;

namespace LightPOS.UnitTests.Application;

public sealed class SaleServiceTests
{
    private static readonly Product Water = new(1, "111", "Water", 1.50m, new Category(1, "Drinks", 0.23m));
    private readonly ServiceFixture _f = new();
    private readonly FakeReceiptPrinter _printer = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private SaleService Sales(CardPaymentStatus card = CardPaymentStatus.Approved) => Sales(new FakeGateway(card));

    private SaleService Sales(FakeGateway gateway) =>
        new(_f.Store, _f.Authorizer, _f.Audit, _f.Store, _f.Clock, gateway, _printer, new SalesOptions("EUR"));

    private static Cart CartWithWater(int quantity = 2)
    {
        var cart = new Cart();
        cart.Add(Water, quantity);
        return cart;
    }

    [Fact]
    public async Task PayCash_StoresTheSaleWithLinesTimeCashierAndPayment()
    {
        var cashier = _f.SignInAs(Permissions.DoSale, name: "Cashier");

        var result = await Sales().PayCashAsync(CartWithWater(), 5m, Ct);

        Assert.True(result.IsSuccess);
        var sale = _f.Store.Sales.Single();
        Assert.Equal((ServiceFixture.Now, cashier.Id, "Cashier"), (sale.CreatedAtUtc, sale.CashierId, sale.CashierName));
        Assert.Equal((PaymentMethod.Cash, 3.69m, 5m, 1.31m), (sale.Payment.Method, sale.Payment.Amount, sale.Payment.Received, sale.Payment.Change));
        Assert.Equal(2, sale.Lines.Single().Quantity);
        var entry = Assert.Single(_f.Store.Audit);
        Assert.Equal((AuditAction.CompleteSale, (int?)cashier.Id), (entry.Action, entry.UserId));
        Assert.Contains("3.69 EUR", entry.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PayCash_WithTooLittleCash_StoresNothingAndKeepsTheCart()
    {
        _f.SignInAs(Permissions.DoSale);
        var cart = CartWithWater();

        var result = await Sales().PayCashAsync(cart, 3.68m, Ct);

        Assert.Equal(ErrorCode.InsufficientCash, result.Error!.Code);
        Assert.Empty(_f.Store.Sales);
        Assert.Equal(2, cart.Lines.Single().Quantity);
    }

    [Fact]
    public async Task PayCash_WithAnEmptyCart_IsRefused()
    {
        _f.SignInAs(Permissions.DoSale);

        Assert.Equal(ErrorCode.EmptyCart, (await Sales().PayCashAsync(new Cart(), 10m, Ct)).Error!.Code);
    }

    [Fact]
    public async Task Selling_WithoutDoSale_IsRefused()
    {
        _f.SignInAs(Permissions.All & ~Permissions.DoSale);
        var gateway = new FakeGateway(CardPaymentStatus.Approved);

        Assert.Equal(ErrorCode.PermissionDenied, (await Sales(gateway).PayCashAsync(CartWithWater(), 10m, Ct)).Error!.Code);
        Assert.Equal(ErrorCode.PermissionDenied, (await Sales(gateway).PayByCardAsync(CartWithWater(), Ct)).Error!.Code);
        Assert.Empty(gateway.Requests);
        Assert.Empty(_f.Store.Sales);
    }

    [Fact]
    public async Task PayByCard_Approved_StoresTheReference()
    {
        _f.SignInAs(Permissions.DoSale);
        var gateway = new FakeGateway(CardPaymentStatus.Approved);

        var result = await Sales(gateway).PayByCardAsync(CartWithWater(), Ct);

        Assert.True(result.IsSuccess);
        var request = Assert.Single(gateway.Requests);
        Assert.Equal((3.69m, "EUR"), (request.Amount, request.Currency));
        Assert.False(string.IsNullOrWhiteSpace(request.IdempotencyKey));
        Assert.Equal((PaymentMethod.Card, "txn-1"), (_f.Store.Sales.Single().Payment.Method, _f.Store.Sales.Single().Payment.Reference));
    }

    [Theory]
    [InlineData(CardPaymentStatus.Declined, ErrorCode.PaymentDeclined)]
    [InlineData(CardPaymentStatus.Failed, ErrorCode.PaymentFailed)]
    public async Task PayByCard_NotApproved_StoresNothingAndKeepsTheCart(CardPaymentStatus status, ErrorCode expected)
    {
        _f.SignInAs(Permissions.DoSale);
        var cart = CartWithWater();

        var result = await Sales(status).PayByCardAsync(cart, Ct);

        Assert.Equal(expected, result.Error!.Code);
        Assert.Empty(_f.Store.Sales);
        Assert.Empty(_f.Store.Audit);
        Assert.Equal(2, cart.Lines.Single().Quantity);
    }

    [Fact]
    public async Task PrintReceipt_NeedsThePermission()
    {
        _f.SignInAs(Permissions.DoSale);
        var sale = (await Sales().PayCashAsync(CartWithWater(), 5m, Ct)).Value;

        Assert.Equal(ErrorCode.PermissionDenied, (await Sales().PrintReceiptAsync(sale, Ct)).Error!.Code);
        Assert.Empty(_printer.Printed);

        _f.SignInAs(Permissions.DoSale | Permissions.PrintReceipt, id: 2, name: "Printer");
        Assert.True((await Sales().PrintReceiptAsync(sale, Ct)).IsSuccess);
        Assert.Same(sale, Assert.Single(_printer.Printed));
    }

    [Fact]
    public async Task FailedSave_StoresNeitherSaleNorAudit()
    {
        _f.SignInAs(Permissions.DoSale);
        _f.Store.FailNextSave = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => Sales().PayCashAsync(CartWithWater(), 5m, Ct));

        Assert.Empty(_f.Store.Sales);
        Assert.Empty(_f.Store.Audit);
    }
}
