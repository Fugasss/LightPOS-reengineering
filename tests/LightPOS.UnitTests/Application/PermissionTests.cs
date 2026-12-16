using LightPOS.Core.Application;
using LightPOS.Core.Domain;
using LightPOS.Core.Sales;
using LightPOS.UnitTests.Fakes;
using Xunit;

namespace LightPOS.UnitTests.Application;

/// <summary>
/// Every permission against every service operation, called directly as a window or any other
/// caller would: allowed with the permission, refused without it, and nothing written or charged
/// when refused (S3).
/// </summary>
public sealed class PermissionTests
{
    private const string Password = "correct-horse-1";
    private static readonly Category Drinks = new(10, "Drinks", 0.23m);
    private static readonly Product Water = new(20, "111", "Water", 1.50m, Drinks);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<string> Operations => new(OperationTable.Keys);

    private static readonly Dictionary<string, (Permissions Required, Func<Services, Task<Result>> Call)> OperationTable = new()
    {
        ["CreateCategory"] = (Permissions.CreateProducts, s => Plain(s.Catalog.CreateCategoryAsync("Snacks", 0.06m, Ct))),
        ["UpdateCategory"] = (Permissions.ModifyProducts, s => Plain(s.Catalog.UpdateCategoryAsync(Drinks.Id, "Cold drinks", 0.23m, Ct))),
        ["RemoveCategory"] = (Permissions.RemoveProducts, s => s.Catalog.RemoveCategoryAsync(11, Ct)),
        ["CreateProduct"] = (Permissions.CreateProducts, s => Plain(s.Catalog.CreateProductAsync("222", "Bread", 0.80m, null, Ct))),
        ["UpdateProduct"] = (Permissions.ModifyProducts, s => Plain(s.Catalog.UpdateProductAsync(Water.Id, "111", "Still water", 1.60m, Drinks.Id, Ct))),
        ["RemoveProduct"] = (Permissions.RemoveProducts, s => s.Catalog.RemoveProductAsync(Water.Id, Ct)),
        ["PayCash"] = (Permissions.DoSale, s => Plain(s.Sales.PayCashAsync(CartWithWater(), 5m, Ct))),
        ["PayByCard"] = (Permissions.DoSale, s => Plain(s.Sales.PayByCardAsync(CartWithWater(), Ct))),
        ["PrintReceipt"] = (Permissions.PrintReceipt, s => s.Sales.PrintReceiptAsync(Sale.Complete(CartWithWater(), ServiceFixture.Now, s.Actor, Payment.Cash(1.85m, 2m)), Ct)),
        ["ListUsers"] = (Permissions.ModifyUser, s => Plain(s.Users.ListUsersAsync(Ct))),
        ["CreateUser"] = (Permissions.CreateUser, s => Plain(s.Users.CreateUserAsync("New", Password, Permissions.None, Ct))),
        ["UpdateUser"] = (Permissions.ModifyUser, s => Plain(s.Users.UpdateUserAsync(2, "Renamed", Permissions.DoSale, null, Ct))),
        ["DeactivateUser"] = (Permissions.RemoveUser, s => s.Users.DeactivateUserAsync(2, Ct)),
    };

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Operation_WithOnlyItsPermission_IsAllowed(string operation)
    {
        var (required, call) = OperationTable[operation];
        var services = Services.SignedInWith(required);

        var result = await call(services);

        Assert.True(result.IsSuccess, $"{operation}: {result.Error?.Message}");
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Operation_WithEveryOtherPermission_IsRefusedAndChangesNothing(string operation)
    {
        var (required, call) = OperationTable[operation];
        var services = Services.SignedInWith(Permissions.All & ~required);

        var result = await call(services);

        Assert.Equal(ErrorCode.PermissionDenied, result.Error!.Code);
        Assert.Equal(0, services.Fixture.Store.Saves);
        Assert.Empty(services.Gateway.Requests);
        Assert.Empty(services.Printer.Printed);
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Operation_WhenSignedOut_IsRefused(string operation)
    {
        var services = Services.SignedInWith(Permissions.All);
        services.Fixture.CurrentUser.SignOut();

        var result = await OperationTable[operation].Call(services);

        Assert.Equal(ErrorCode.NotSignedIn, result.Error!.Code);
        Assert.Equal(0, services.Fixture.Store.Saves);
    }

    [Fact]
    public void EveryPermission_IsCoveredByAnOperation_ExceptApplyDiscount()
    {
        var covered = OperationTable.Values.Aggregate(Permissions.None, (all, o) => all | o.Required);

        // No operation gives discounts: the legacy application had the permission but no discount
        // feature, and the new one keeps the flag only so that imported users keep their values.
        Assert.Equal(Permissions.All & ~Permissions.ApplyDiscount, covered);
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task ApplyDiscountAlone_AllowsNothing(string operation)
    {
        var services = Services.SignedInWith(Permissions.ApplyDiscount);

        Assert.Equal(ErrorCode.PermissionDenied, (await OperationTable[operation].Call(services)).Error!.Code);
    }

    [Fact]
    public async Task CreateUser_CannotGrantPermissionsTheActorLacks()
    {
        var services = Services.SignedInWith(Permissions.CreateUser);

        var result = await services.Users.CreateUserAsync("Accomplice", Password, Permissions.All, Ct);

        Assert.Equal(ErrorCode.PermissionDenied, result.Error?.Code);
        Assert.DoesNotContain(services.Fixture.Store.Users, u => u.UserName == "Accomplice");
    }

    [Fact]
    public async Task UpdateUser_CannotGrantPermissionsTheActorLacks()
    {
        var services = Services.SignedInWith(Permissions.ModifyUser);

        var result = await services.Users.UpdateUserAsync(2, "Cashier", Permissions.All, null, Ct);

        Assert.Equal(ErrorCode.PermissionDenied, result.Error?.Code);
        Assert.Equal(Permissions.DoSale, services.Fixture.Store.Users.Single(u => u.Id == 2).Permissions);
    }

    [Fact]
    public async Task UpdateUser_CannotChangeTheActorsOwnPermissions()
    {
        var services = Services.SignedInWith(Permissions.ModifyUser | Permissions.DoSale);

        var result = await services.Users.UpdateUserAsync(services.Actor.Id, "Actor", Permissions.ModifyUser, null, Ct);

        Assert.Equal(ErrorCode.PermissionDenied, result.Error?.Code);
        Assert.Equal(Permissions.ModifyUser | Permissions.DoSale, services.Fixture.Store.Users.Single(u => u.Id == services.Actor.Id).Permissions);
    }

    [Fact]
    public async Task UpdateUser_MayKeepPermissionsOfTheTargetThatTheActorLacks()
    {
        var services = Services.SignedInWith(Permissions.ModifyUser);
        services.Fixture.Store.Users[services.Fixture.Store.Users.FindIndex(u => u.Id == 2)] =
            new User(2, "Cashier", "hash:secret", Permissions.DoSale | Permissions.PrintReceipt);

        // Renaming a user must not require holding every permission they already have.
        var result = await services.Users.UpdateUserAsync(2, "Senior cashier", Permissions.DoSale | Permissions.PrintReceipt, null, Ct);

        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    private static Cart CartWithWater()
    {
        var cart = new Cart();
        cart.Add(Water, 1);
        return cart;
    }

    private static async Task<Result> Plain<T>(Task<Result<T>> call) => await call;

    private sealed class Services
    {
        private Services(ServiceFixture fixture, User actor)
        {
            Fixture = fixture;
            Actor = actor;
        }

        public ServiceFixture Fixture { get; }

        public User Actor { get; }

        public FakeGateway Gateway { get; } = new(LightPOS.Core.Abstractions.CardPaymentStatus.Approved);

        public FakeReceiptPrinter Printer { get; } = new();

        public CatalogService Catalog => new(Fixture.Store, Fixture.Store, Fixture.Authorizer, Fixture.Audit, Fixture.Store);

        public SaleService Sales => new(Fixture.Store, Fixture.Authorizer, Fixture.Audit, Fixture.Store, Fixture.Clock, Gateway, Printer, new SalesOptions("EUR"));

        public UserService Users => Fixture.Users;

        public static Services SignedInWith(Permissions permissions)
        {
            var fixture = new ServiceFixture();
            var actor = fixture.SignInAs(permissions);
            fixture.Seed(2, "Cashier", Permissions.DoSale);
            // A second administrator, so that no last-administrator rule decides a result here.
            fixture.Seed(3, "Admin", Permissions.All);
            fixture.Store.Categories.Add(Drinks);
            fixture.Store.Categories.Add(new Category(11, "Unused", 0m));
            fixture.Store.Products.Add(Water);
            return new Services(fixture, actor);
        }
    }
}
