using Microsoft.Data.Sqlite;
using Xunit;

namespace LightPOS.IntegrationTests;

public sealed class SchemaTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migrations_CreateEveryTable()
    {
        await using var db = await TestDatabase.CreateAsync(Ct);

        var tables = await db.ScalarAsync(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('Users','Categories','Products','Sales','SaleLines','AuditEntries')", Ct);

        Assert.Equal(6, tables);
    }

    [Fact]
    public async Task Barcode_IsUnique()
    {
        await using var db = await TestDatabase.CreateAsync(Ct);
        await db.ExecuteAsync("INSERT INTO Products (Barcode, Name, UnitPriceCents) VALUES ('111', 'Water', 150)", Ct);

        var error = await Assert.ThrowsAsync<SqliteException>(() =>
            db.ExecuteAsync("INSERT INTO Products (Barcode, Name, UnitPriceCents) VALUES ('111', 'Juice', 399)", Ct));

        Assert.Contains("UNIQUE", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UserName_IsUniqueIgnoringCase()
    {
        await using var db = await TestDatabase.CreateAsync(Ct);
        await db.ExecuteAsync("INSERT INTO Users (UserName, PasswordHash, Permissions, IsActive) VALUES ('Admin', 'h', 511, 1)", Ct);

        await Assert.ThrowsAsync<SqliteException>(() =>
            db.ExecuteAsync("INSERT INTO Users (UserName, PasswordHash, Permissions, IsActive) VALUES ('ADMIN', 'h', 1, 1)", Ct));
    }

    [Theory]
    [InlineData("INSERT INTO Products (Barcode, Name, UnitPriceCents) VALUES ('1', 'Free', 0)")]
    [InlineData("INSERT INTO Categories (Name, TaxRateBasisPoints) VALUES ('Too much', 10000)")]
    [InlineData("INSERT INTO Users (UserName, PasswordHash, Permissions, IsActive) VALUES ('  ', 'h', 1, 1)")]
    public async Task CheckConstraints_RejectInvalidRows(string sql)
    {
        await using var db = await TestDatabase.CreateAsync(Ct);

        var error = await Assert.ThrowsAsync<SqliteException>(() => db.ExecuteAsync(sql, Ct));

        Assert.Contains("CHECK", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Category_InUse_CannotBeDeleted()
    {
        await using var db = await TestDatabase.CreateAsync(Ct);
        await db.ExecuteAsync("INSERT INTO Categories (Id, Name, TaxRateBasisPoints) VALUES (1, 'Drinks', 2300)", Ct);
        await db.ExecuteAsync("INSERT INTO Products (Barcode, Name, UnitPriceCents, CategoryId) VALUES ('111', 'Water', 150, 1)", Ct);

        var error = await Assert.ThrowsAsync<SqliteException>(() => db.ExecuteAsync("DELETE FROM Categories WHERE Id = 1", Ct));

        Assert.Contains("FOREIGN KEY", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task User_WithSales_CannotBeDeleted()
    {
        await using var db = await TestDatabase.CreateAsync(Ct);
        await db.ExecuteAsync("INSERT INTO Users (Id, UserName, PasswordHash, Permissions, IsActive) VALUES (1, 'Cashier', 'h', 1, 1)", Ct);
        await db.ExecuteAsync(
            "INSERT INTO Sales (CreatedAtUtcMs, CashierId, CashierName, PaymentMethod, AmountCents, ReceivedCents, ChangeCents, Status, TotalCents) VALUES (0, 1, 'Cashier', 0, 369, 500, 131, 0, 369)", Ct);

        // D4: the legacy cascade deleted (or failed to delete) the sales of a removed user.
        await Assert.ThrowsAsync<SqliteException>(() => db.ExecuteAsync("DELETE FROM Users WHERE Id = 1", Ct));
    }

    [Fact]
    public async Task MoneyInCents_SortsByValue()
    {
        await using var db = await TestDatabase.CreateAsync(Ct);
        await db.ExecuteAsync("INSERT INTO Products (Barcode, Name, UnitPriceCents) VALUES ('1', 'Ten', 1000), ('2', 'Nine', 900), ('3', 'Hundred', 10000)", Ct);

        // As text, '10.00' < '100.00' < '9.00'; as cents the order is by value.
        Assert.Equal(900, await db.ScalarAsync("SELECT UnitPriceCents FROM Products ORDER BY UnitPriceCents LIMIT 1", Ct));
        Assert.Equal(10000, await db.ScalarAsync("SELECT MAX(UnitPriceCents) FROM Products", Ct));
    }
}
