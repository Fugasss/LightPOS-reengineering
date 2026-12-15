using LightPOS.Core.Domain;
using Xunit;

namespace LightPOS.UnitTests.Domain;

public sealed class DomainTypeTests
{
    [Fact]
    public void Product_WithoutCategory_IsNotTaxed()
    {
        var product = new Product(1, "111", "Gift bag", 2.00m, category: null);

        Assert.Equal(0m, product.TaxRate);
    }

    [Fact]
    public void Product_TakesTheTaxRateOfItsCategory()
    {
        var product = new Product(1, "111", "Water", 1.50m, new Category(1, "Drinks", 0.23m));

        Assert.Equal(0.23m, product.TaxRate);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Product_RejectsAPriceThatIsNotPositive(decimal price)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Product(1, "111", "Water", price, null));
    }

    [Fact]
    public void Product_RejectsMoreThanTwoDecimals()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Product(1, "111", "Water", 1.505m, null));
    }

    [Fact]
    public void Category_RejectsMoreThanFourDecimals()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Category(1, "Drinks", 0.23005m));
        Assert.Equal(0.0825m, new Category(1, "Drinks", 0.0825m).TaxRate);
    }

    [Theory]
    [InlineData("", "Water")]
    [InlineData("111", " ")]
    public void Product_RequiresBarcodeAndName(string barcode, string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => new Product(1, barcode, name, 1m, null));
    }

    [Fact]
    public void Product_TrimsBarcodeAndName()
    {
        var product = new Product(1, " 111 ", " Water ", 1m, null);

        Assert.Equal("111", product.Barcode);
        Assert.Equal("Water", product.Name);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1)]
    [InlineData(23)]
    public void Category_RejectsATaxRateOutsideZeroToOne(decimal taxRate)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Category(1, "Drinks", taxRate));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.23)]
    [InlineData(0.99)]
    public void Category_AcceptsAFractionAsTaxRate(decimal taxRate)
    {
        Assert.Equal(taxRate, new Category(1, "Drinks", taxRate).TaxRate);
    }

    [Fact]
    public void User_Has_RequiresEveryFlag()
    {
        var user = new User(1, "Cashier", "hash", Permissions.DoSale | Permissions.PrintReceipt);

        Assert.True(user.Has(Permissions.DoSale));
        Assert.True(user.Has(Permissions.DoSale | Permissions.PrintReceipt));
        Assert.False(user.Has(Permissions.DoSale | Permissions.ApplyDiscount));
    }

    [Fact]
    public void User_Inactive_HasNoPermission()
    {
        var user = new User(1, "Former", "hash", Permissions.All, isActive: false);

        Assert.False(user.Has(Permissions.DoSale));
        Assert.False(user.IsAdministrator);
    }

    [Fact]
    public void User_IsAdministrator_WithAllUserManagementPermissions()
    {
        Assert.True(new User(1, "Admin", "hash", Permissions.ManageUsers).IsAdministrator);
        Assert.False(new User(2, "Clerk", "hash", Permissions.CreateUser | Permissions.ModifyUser).IsAdministrator);
    }

    [Fact]
    public void Permission_ValuesMatchTheLegacyApplication()
    {
        Assert.Equal(1, (int)Permissions.DoSale);
        Assert.Equal(2, (int)Permissions.PrintReceipt);
        Assert.Equal(4, (int)Permissions.CreateUser);
        Assert.Equal(8, (int)Permissions.RemoveUser);
        Assert.Equal(16, (int)Permissions.ModifyUser);
        Assert.Equal(32, (int)Permissions.ApplyDiscount);
        Assert.Equal(64, (int)Permissions.CreateProducts);
        Assert.Equal(128, (int)Permissions.ModifyProducts);
        Assert.Equal(256, (int)Permissions.RemoveProducts);
        Assert.Equal(511, (int)Permissions.All);
    }
}
