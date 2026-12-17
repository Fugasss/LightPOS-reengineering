using LightPOS.Core.Application;
using LightPOS.Core.Domain;
using LightPOS.UnitTests.Fakes;
using Xunit;

namespace LightPOS.UnitTests.Application;

public sealed class CatalogServiceTests
{
    private readonly ServiceFixture _f = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private CatalogService Catalog => new(_f.Store, _f.Store, _f.Authorizer, _f.Audit, _f.Store);

    [Fact]
    public async Task CreateCategory_StoresAndAudits()
    {
        var actor = _f.SignInAs(Permissions.CreateProducts);

        var result = await Catalog.CreateCategoryAsync(" Drinks ", 0.23m, Ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(("Drinks", 0.23m), (_f.Store.Categories.Single().Name, _f.Store.Categories.Single().TaxRate));
        var entry = Assert.Single(_f.Store.Audit);
        Assert.Equal((AuditAction.CreateCategory, (int?)actor.Id, "Drinks"), (entry.Action, entry.UserId, entry.Description));
    }

    [Theory]
    [InlineData("", 0.23)]
    [InlineData("Drinks", 1)]
    [InlineData("Drinks", -0.1)]
    public async Task CreateCategory_InvalidInput_IsAValidationErrorWithAReadableMessage(string name, decimal taxRate)
    {
        _f.SignInAs(Permissions.CreateProducts);

        var result = await Catalog.CreateCategoryAsync(name, taxRate, Ct);

        Assert.Equal(ErrorCode.Validation, result.Error!.Code);
        Assert.DoesNotContain("Parameter", result.Error.Message, StringComparison.Ordinal);
        Assert.Empty(_f.Store.Categories);
    }

    [Fact]
    public async Task CreateProduct_StoresTheProductWithItsCategory_AndAuditsTheGivenName()
    {
        _f.SignInAs(Permissions.CreateProducts);
        var drinks = (await Catalog.CreateCategoryAsync("Drinks", 0.23m, Ct)).Value;

        var result = await Catalog.CreateProductAsync("111", "Water", 1.50m, drinks.Id, Ct);

        Assert.True(result.IsSuccess);
        var stored = _f.Store.Products.Single();
        Assert.Equal(("111", "Water", 1.50m, drinks.Id), (stored.Barcode, stored.Name, stored.UnitPrice, stored.Category!.Id));
        // F6: the audit record carries the name that was saved.
        Assert.Equal("Water (111)", _f.Store.Audit.Last().Description);
    }

    [Fact]
    public async Task CreateProduct_WithoutCategory_IsAllowed()
    {
        _f.SignInAs(Permissions.CreateProducts);

        var result = await Catalog.CreateProductAsync("555", "Gift bag", 2m, null, Ct);

        Assert.Equal(0m, result.Value.TaxRate);
    }

    [Fact]
    public async Task CreateProduct_WithADuplicateBarcode_IsRefusedBeforeWriting()
    {
        _f.SignInAs(Permissions.CreateProducts);
        await Catalog.CreateProductAsync("111", "Water", 1.50m, null, Ct);
        var savesBefore = _f.Store.Saves;

        var result = await Catalog.CreateProductAsync(" 111 ", "Other water", 1.20m, null, Ct);

        // F8: the legacy form only showed an icon and the database failed on a background thread.
        Assert.Equal(ErrorCode.DuplicateBarcode, result.Error!.Code);
        Assert.Contains("Water", result.Error.Message, StringComparison.Ordinal);
        Assert.Single(_f.Store.Products);
        Assert.Equal(savesBefore, _f.Store.Saves);
    }

    [Theory]
    [InlineData("", "Water", "A product needs a barcode.")]
    [InlineData("111", " ", "A product needs a name.")]
    public async Task CreateProduct_WithAnEmptyField_SaysWhichFieldIsMissing(string barcode, string name, string message)
    {
        _f.SignInAs(Permissions.CreateProducts);

        var result = await Catalog.CreateProductAsync(barcode, name, 1.50m, null, Ct);

        // The window shows this text as it is; the generic .NET message did not name the field.
        Assert.Equal((ErrorCode.Validation, message), (result.Error!.Code, result.Error.Message));
        Assert.Empty(_f.Store.Products);
    }

    [Fact]
    public async Task CreateCategory_WithoutAName_SaysTheNameIsMissing()
    {
        _f.SignInAs(Permissions.CreateProducts);

        var result = await Catalog.CreateCategoryAsync(" ", 0.23m, Ct);

        Assert.Equal((ErrorCode.Validation, "A category needs a name."), (result.Error!.Code, result.Error.Message));
    }

    [Fact]
    public async Task CreateProduct_WithAnUnknownCategory_IsNotFound()
    {
        _f.SignInAs(Permissions.CreateProducts);

        Assert.Equal(ErrorCode.NotFound, (await Catalog.CreateProductAsync("111", "Water", 1m, 999, Ct)).Error!.Code);
    }

    [Theory]
    [InlineData("111", "Water", 0)]
    [InlineData("", "Water", 1)]
    [InlineData("111", "", 1)]
    public async Task CreateProduct_InvalidInput_IsAValidationError(string barcode, string name, decimal price)
    {
        _f.SignInAs(Permissions.CreateProducts);

        Assert.Equal(ErrorCode.Validation, (await Catalog.CreateProductAsync(barcode, name, price, null, Ct)).Error!.Code);
    }

    [Fact]
    public async Task UpdateProduct_KeepsItsOwnBarcode_ButNotAnotherOne()
    {
        _f.SignInAs(Permissions.CreateProducts | Permissions.ModifyProducts);
        var water = (await Catalog.CreateProductAsync("111", "Water", 1.50m, null, Ct)).Value;
        await Catalog.CreateProductAsync("222", "Juice", 3.99m, null, Ct);

        var renamed = await Catalog.UpdateProductAsync(water.Id, "111", "Still water", 1.60m, null, Ct);
        var clash = await Catalog.UpdateProductAsync(water.Id, "222", "Still water", 1.60m, null, Ct);

        Assert.True(renamed.IsSuccess);
        Assert.Equal(("Still water", 1.60m), (_f.Store.Products.Single(p => p.Id == water.Id).Name, _f.Store.Products.Single(p => p.Id == water.Id).UnitPrice));
        Assert.Equal(ErrorCode.DuplicateBarcode, clash.Error!.Code);
        Assert.Equal(AuditAction.EditProduct, _f.Store.Audit.Last().Action);
    }

    [Fact]
    public async Task RemoveCategory_InUse_IsRefused()
    {
        _f.SignInAs(Permissions.CreateProducts | Permissions.RemoveProducts);
        var drinks = (await Catalog.CreateCategoryAsync("Drinks", 0.23m, Ct)).Value;
        await Catalog.CreateProductAsync("111", "Water", 1m, drinks.Id, Ct);

        Assert.Equal(ErrorCode.InUse, (await Catalog.RemoveCategoryAsync(drinks.Id, Ct)).Error!.Code);
        Assert.Single(_f.Store.Categories);
    }

    [Fact]
    public async Task RemoveProductAndCategory_DeleteAndAudit()
    {
        _f.SignInAs(Permissions.CreateProducts | Permissions.RemoveProducts);
        var drinks = (await Catalog.CreateCategoryAsync("Drinks", 0.23m, Ct)).Value;
        var water = (await Catalog.CreateProductAsync("111", "Water", 1m, drinks.Id, Ct)).Value;

        Assert.True((await Catalog.RemoveProductAsync(water.Id, Ct)).IsSuccess);
        Assert.True((await Catalog.RemoveCategoryAsync(drinks.Id, Ct)).IsSuccess);

        Assert.Empty(_f.Store.Products);
        Assert.Empty(_f.Store.Categories);
        Assert.Equal([AuditAction.RemoveProduct, AuditAction.RemoveCategory], _f.Store.Audit.Skip(2).Select(a => a.Action));
    }

    public static TheoryData<Permissions, string> Operations => new()
    {
        { Permissions.CreateProducts, "create category" },
        { Permissions.ModifyProducts, "update category" },
        { Permissions.RemoveProducts, "remove category" },
        { Permissions.CreateProducts, "create product" },
        { Permissions.ModifyProducts, "update product" },
        { Permissions.RemoveProducts, "remove product" },
    };

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task EveryChange_WithoutItsPermission_IsRefused(Permissions required, string operation)
    {
        _f.Store.Categories.Add(new Category(50, "Drinks", 0.1m));
        _f.Store.Products.Add(new Product(60, "111", "Water", 1m, null));
        _f.SignInAs(Permissions.All & ~required);

        Result result = operation switch
        {
            "create category" => await Catalog.CreateCategoryAsync("Bakery", 0.06m, Ct),
            "update category" => await Catalog.UpdateCategoryAsync(50, "Beverages", 0.1m, Ct),
            "remove category" => await Catalog.RemoveCategoryAsync(50, Ct),
            "create product" => await Catalog.CreateProductAsync("222", "Juice", 2m, null, Ct),
            "update product" => await Catalog.UpdateProductAsync(60, "111", "Still water", 1m, null, Ct),
            _ => await Catalog.RemoveProductAsync(60, Ct),
        };

        Assert.Equal(ErrorCode.PermissionDenied, result.Error!.Code);
        Assert.Empty(_f.Store.Audit);
        Assert.Equal(0, _f.Store.Saves);
    }

    [Fact]
    public async Task Listing_NeedsASignedInUser()
    {
        Assert.Equal(ErrorCode.NotSignedIn, (await Catalog.ListProductsAsync(Ct)).Error!.Code);

        _f.SignInAs(Permissions.DoSale);
        _f.Store.Products.Add(new Product(1, "2", "Zucchini", 1m, null));
        _f.Store.Products.Add(new Product(2, "1", "apple", 1m, null));

        Assert.Equal(["apple", "Zucchini"], (await Catalog.ListProductsAsync(Ct)).Value.Select(p => p.Name));
    }
}
