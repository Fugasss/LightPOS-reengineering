using LightPOS.Core.Abstractions;
using LightPOS.Core.Application;
using LightPOS.Core.Domain;
using LightPOS.Core.Sales;
using LightPOS.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LightPOS.IntegrationTests;

public sealed class RepositoryTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ServicesOnTheDataLayer_StoreAndReadEverything()
    {
        await using var db = await TestDatabase.CreateAsync(Ct);
        var currentUser = new TestCurrentUser();
        await using var app = AppHarness.Build(db, currentUser);

        var admin = await app.InScopeAsync<UserService, Result<User>>(s => s.CreateFirstAdministratorAsync("Admin", "correct-horse-1", Ct));
        var signedIn = await app.InScopeAsync<AuthenticationService, Result<User>>(s => s.SignInAsync("ADMIN", "correct-horse-1", Ct));
        var drinks = await app.InScopeAsync<CatalogService, Result<Category>>(s => s.CreateCategoryAsync("Drinks", 0.23m, Ct));
        var water = await app.InScopeAsync<CatalogService, Result<Product>>(s => s.CreateProductAsync("111", "Water", 1.50m, drinks.Value.Id, Ct));
        var giftBag = await app.InScopeAsync<CatalogService, Result<Product>>(s => s.CreateProductAsync("555", "Gift bag", 2.00m, null, Ct));
        var cart = new Cart();
        cart.Add(water.Value, 2);
        cart.Add(giftBag.Value, 1);
        var sale = await app.InScopeAsync<SaleService, Result<Sale>>(s => s.PayCashAsync(cart, 10m, Ct));

        Assert.True(admin.IsSuccess && signedIn.IsSuccess && sale.IsSuccess);
        Assert.True(sale.Value.Id > 0);

        await using var scope = app.CreateAsyncScope();
        var products = await scope.ServiceProvider.GetRequiredService<IProductRepository>().ListAsync(Ct);
        Assert.Equal([("111", 1.50m, 0.23m), ("555", 2.00m, 0m)], products.Select(p => (p.Barcode, p.UnitPrice, p.TaxRate)));

        var stored = Assert.Single(await scope.ServiceProvider.GetRequiredService<ISaleRepository>().ListAsync(Ct));
        Assert.Equal(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero), stored.CreatedAtUtc);
        Assert.Equal((admin.Value.Id, "Admin"), (stored.CashierId, stored.CashierName));
        Assert.Equal((PaymentMethod.Cash, 5.69m, 10m, 4.31m), (stored.Payment.Method, stored.Payment.Amount, stored.Payment.Received, stored.Payment.Change));
        Assert.Equal([("Water", 2, 3.69m), ("Gift bag", 1, 2.00m)], stored.Lines.Select(l => (l.ProductName, l.Quantity, l.LineTotal)));

        var audit = await scope.ServiceProvider.GetRequiredService<IAuditLog>().ListAsync(Ct);
        Assert.Equal(
            [AuditAction.CreateUser, AuditAction.Login, AuditAction.CreateCategory, AuditAction.CreateProduct, AuditAction.CreateProduct, AuditAction.CompleteSale],
            audit.Select(a => a.Action));
        Assert.Equal(5.69m * 100, await db.ScalarAsync("SELECT TotalCents FROM Sales", Ct));
    }

    [Fact]
    public async Task ProductFoundByBarcode_InANewScope_HasItsCategoryAndCanBePriced()
    {
        // F10: the legacy lookup by barcode did not load the category, and pricing the result threw.
        await using var db = await TestDatabase.CreateAsync(Ct);
        await using var app = AppHarness.Build(db, new TestCurrentUser());
        await app.InScopeAsync<UserService, Result<User>>(s => s.CreateFirstAdministratorAsync("Admin", "correct-horse-1", Ct));
        await app.InScopeAsync<AuthenticationService, Result<User>>(s => s.SignInAsync("Admin", "correct-horse-1", Ct));
        var drinks = await app.InScopeAsync<CatalogService, Result<Category>>(s => s.CreateCategoryAsync("Drinks", 0.23m, Ct));
        await app.InScopeAsync<CatalogService, Result<Product>>(s => s.CreateProductAsync("111", "Water", 1.50m, drinks.Value.Id, Ct));

        await using var scope = app.CreateAsyncScope();
        var found = await scope.ServiceProvider.GetRequiredService<IProductRepository>().FindByBarcodeAsync(" 111 ", Ct);

        Assert.Equal(("Drinks", 0.23m), (found!.Category!.Name, found.TaxRate));
        Assert.Equal(3.69m, LightPOS.Core.Pricing.PriceCalculator.LineTotal(found, 2));
    }

    [Fact]
    public async Task SellingAProductAgain_KeepsBothSales()
    {
        await using var db = await TestDatabase.CreateAsync(Ct);
        var currentUser = new TestCurrentUser();
        await using var app = AppHarness.Build(db, currentUser);
        await app.InScopeAsync<UserService, Result<User>>(s => s.CreateFirstAdministratorAsync("Admin", "correct-horse-1", Ct));
        await app.InScopeAsync<AuthenticationService, Result<User>>(s => s.SignInAsync("Admin", "correct-horse-1", Ct));
        var water = (await app.InScopeAsync<CatalogService, Result<Product>>(s => s.CreateProductAsync("111", "Water", 1.50m, null, Ct))).Value;

        for (var i = 0; i < 2; i++)
        {
            var cart = new Cart();
            cart.Add(water);
            await app.InScopeAsync<SaleService, Result<Sale>>(s => s.PayCashAsync(cart, 2m, Ct));
        }

        // D2: in the legacy schema the second sale took the product away from the first.
        Assert.Equal(2, await db.ScalarAsync("SELECT COUNT(*) FROM SaleLines WHERE ProductId = " + water.Id, Ct));
        Assert.Equal(2, await db.ScalarAsync("SELECT COUNT(DISTINCT SaleId) FROM SaleLines", Ct));
    }

    [Fact]
    public async Task FailedUnitOfWork_RollsBackEverythingAndTheNextOneWorks()
    {
        await using var db = await TestDatabase.CreateAsync(Ct);
        await using (var context = db.NewContext())
        await using (var unitOfWork = new EfUnitOfWork(context))
        {
            var products = new LightPOS.Data.Repositories.ProductRepository(context, unitOfWork);
            await products.AddAsync(new Product(0, "111", "Water", 1.50m, null), Ct);
            await products.AddAsync(new Product(0, "222", "Juice", 3.99m, null), Ct);
            context.Products.Add(new LightPOS.Data.Entities.ProductEntity { Barcode = "111", Name = "Clash", UnitPriceCents = 1 });

            // The commit fails on the duplicate barcode; the two earlier, already flushed products
            // must go too. A3: the legacy wrapper committed even when the block failed.
            await Assert.ThrowsAsync<DbUpdateException>(() => unitOfWork.SaveChangesAsync(Ct));
        }

        Assert.Equal(0, await db.ScalarAsync("SELECT COUNT(*) FROM Products", Ct));

        await using (var context = db.NewContext())
        await using (var unitOfWork = new EfUnitOfWork(context))
        {
            await new LightPOS.Data.Repositories.ProductRepository(context, unitOfWork).AddAsync(new Product(0, "333", "Tea", 2m, null), Ct);
            await unitOfWork.SaveChangesAsync(Ct);
        }

        Assert.Equal(1, await db.ScalarAsync("SELECT COUNT(*) FROM Products", Ct));
    }

    [Fact]
    public async Task UnitOfWork_DisposedWithoutCommit_LeavesNothing()
    {
        await using var db = await TestDatabase.CreateAsync(Ct);
        await using (var context = db.NewContext())
        await using (var unitOfWork = new EfUnitOfWork(context))
        {
            await new LightPOS.Data.Repositories.ProductRepository(context, unitOfWork).AddAsync(new Product(0, "111", "Water", 1.50m, null), Ct);
        }

        Assert.Equal(0, await db.ScalarAsync("SELECT COUNT(*) FROM Products", Ct));
    }

    [Fact]
    public async Task UnitOfWork_DisposedSynchronously_RollsBackToo()
    {
        await using var db = await TestDatabase.CreateAsync(Ct);
        await using (var context = db.NewContext())
        {
            using var unitOfWork = new EfUnitOfWork(context);
            await new LightPOS.Data.Repositories.ProductRepository(context, unitOfWork).AddAsync(new Product(0, "111", "Water", 1.50m, null), Ct);
        }

        Assert.Equal(0, await db.ScalarAsync("SELECT COUNT(*) FROM Products", Ct));
    }

    [Fact]
    public async Task DuplicateBarcode_FromTwoTerminals_IsStoppedByTheDatabase()
    {
        await using var db = await TestDatabase.CreateAsync(Ct);
        await using var context = db.NewContext();
        await using var unitOfWork = new EfUnitOfWork(context);
        var products = new LightPOS.Data.Repositories.ProductRepository(context, unitOfWork);
        await products.AddAsync(new Product(0, "111", "Water", 1.50m, null), Ct);
        await unitOfWork.SaveChangesAsync(Ct);

        await Assert.ThrowsAsync<DbUpdateException>(() => products.AddAsync(new Product(0, "111", "Other", 1m, null), Ct));
        Assert.Equal(1, await db.ScalarAsync("SELECT COUNT(*) FROM Products", Ct));
    }
}
