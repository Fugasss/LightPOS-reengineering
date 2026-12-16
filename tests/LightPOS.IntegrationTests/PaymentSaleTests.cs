using LightPOS.Core.Abstractions;
using LightPOS.Core.Application;
using LightPOS.Core.Domain;
using LightPOS.Core.Sales;
using LightPOS.Infrastructure.Payments;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LightPOS.IntegrationTests;

/// <summary>Sales through the services, the real data layer and both card terminals.</summary>
public sealed class PaymentSaleTests(PaymentMockFactory factory) : IClassFixture<PaymentMockFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<(TestDatabase Db, ServiceProvider App, Product Water)> StartAsync(IPaymentGateway gateway)
    {
        var db = await TestDatabase.CreateAsync(Ct);
        var app = AppHarness.Build(db, new TestCurrentUser(), gateway: gateway);
        await app.InScopeAsync<UserService, Result<User>>(s => s.CreateFirstAdministratorAsync("Admin", "correct-horse-1", Ct));
        await app.InScopeAsync<AuthenticationService, Result<User>>(s => s.SignInAsync("Admin", "correct-horse-1", Ct));
        var water = (await app.InScopeAsync<CatalogService, Result<Product>>(s => s.CreateProductAsync("111", "Water", 1.50m, null, Ct))).Value;
        return (db, app, water);
    }

    public static TheoryData<string> Terminals => ["simulated", "http"];

    private IPaymentGateway Terminal(string kind, PaymentScenario scenario) => kind == "simulated"
        ? new SimulatedPaymentGateway(new SimulatedTerminalOptions { Scenario = scenario })
        : new HttpPaymentGateway(factory.CreateClient(), new HttpPaymentGatewayOptions { BaseAddress = factory.Server.BaseAddress, Scenario = scenario });

    [Theory]
    [MemberData(nameof(Terminals))]
    public async Task ApprovedCardPayment_StoresACompleteSale(string terminal)
    {
        var (db, app, water) = await StartAsync(Terminal(terminal, PaymentScenario.Approve));
        await using var _ = db;
        await using var __ = app;
        var cart = new Cart();
        cart.Add(water, 3);

        var result = await app.InScopeAsync<SaleService, Result<Sale>>(s => s.PayByCardAsync(cart, Ct));

        Assert.True(result.IsSuccess, result.Error?.Message);
        await using var scope = app.CreateAsyncScope();
        var sale = Assert.Single(await scope.ServiceProvider.GetRequiredService<ISaleRepository>().ListAsync(Ct));
        Assert.Equal((PaymentMethod.Card, 4.50m, 0m), (sale.Payment.Method, sale.Payment.Amount, sale.Payment.Change));
        Assert.False(string.IsNullOrWhiteSpace(sale.Payment.Reference));
        Assert.Equal((3, "Water"), (sale.Lines.Single().Quantity, sale.Lines.Single().ProductName));
        Assert.Equal("Admin", sale.CashierName);
        Assert.Equal(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero), sale.CreatedAtUtc);
    }

    [Theory]
    [MemberData(nameof(Terminals))]
    public async Task DeclinedCardPayment_StoresNothing(string terminal)
    {
        var (db, app, water) = await StartAsync(Terminal(terminal, PaymentScenario.Decline));
        await using var _ = db;
        await using var __ = app;
        var cart = new Cart();
        cart.Add(water);

        var result = await app.InScopeAsync<SaleService, Result<Sale>>(s => s.PayByCardAsync(cart, Ct));

        Assert.Equal(ErrorCode.PaymentDeclined, result.Error!.Code);
        Assert.Equal(0, await db.ScalarAsync("SELECT COUNT(*) FROM Sales", Ct));
        Assert.Equal(0, await db.ScalarAsync("SELECT COUNT(*) FROM AuditEntries WHERE Action = 'CompleteSale'", Ct));
        Assert.Single(cart.Lines);
    }

    [Fact]
    public async Task CashPayment_StoresACompleteSale()
    {
        var (db, app, water) = await StartAsync(Terminal("simulated", PaymentScenario.Approve));
        await using var _ = db;
        await using var __ = app;
        var cart = new Cart();
        cart.Add(water, 2);

        var result = await app.InScopeAsync<SaleService, Result<Sale>>(s => s.PayCashAsync(cart, 5m, Ct));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, await db.ScalarAsync("SELECT COUNT(*) FROM Sales WHERE PaymentMethod = 0 AND AmountCents = 300 AND ChangeCents = 200", Ct));
        Assert.Equal(1, await db.ScalarAsync("SELECT COUNT(*) FROM SaleLines WHERE Quantity = 2", Ct));
    }
}
