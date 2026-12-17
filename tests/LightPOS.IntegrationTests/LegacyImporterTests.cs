using System.Security.Cryptography;
using LightPOS.Data;
using LightPOS.Data.Legacy;
using LightPOS.Data.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LightPOS.IntegrationTests;

public sealed class LegacyImporterTests : IDisposable
{
    private static readonly LegacyImportOptions Utc = new(TimeZoneInfo.Utc);
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "lightpos-import", Guid.NewGuid().ToString("N"));

    public LegacyImporterTests()
    {
        Directory.CreateDirectory(_folder);
        LegacyPath = Path.Combine(_folder, "legacy", "POS.db");
        Directory.CreateDirectory(Path.GetDirectoryName(LegacyPath)!);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "fixtures", "legacy-POS.db"), LegacyPath);
        TargetPath = Path.Combine(_folder, "new", "LightPOS.db");
        Directory.CreateDirectory(Path.GetDirectoryName(TargetPath)!);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string LegacyPath { get; }

    private string TargetPath { get; }

    private static LegacyImporter Importer => new(new TestClock());

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Fixture_IsImportedWithoutLoss()
    {
        var legacyHash = Hash(LegacyPath);

        var report = await Importer.ImportAsync(LegacyPath, TargetPath, Utc, Ct);

        Assert.False(report.AlreadyImported);
        Assert.Equal(new LegacyImportCounts(3, 2, 5, 13, 1, 9.19m, 5.121m), report.Legacy);
        Assert.Equal(report.Legacy, report.Imported);
        Assert.Equal(legacyHash, Hash(LegacyPath));
        Assert.Equal(legacyHash, Hash(report.BackupPath!));
        Assert.Contains(report.Warnings, w => w.Contains("customer", StringComparison.Ordinal));

        await using var db = new TestDatabaseView(TargetPath);
        Assert.Equal(511, await db.ScalarAsync("SELECT Permissions FROM Users WHERE UserName = 'administrator'", Ct));
        Assert.Equal(3, await db.ScalarAsync($"SELECT COUNT(*) FROM Users WHERE PasswordHash LIKE '{LegacyImporter.PasswordHashPrefix}%'", Ct));
        Assert.Equal(2300, await db.ScalarAsync("SELECT TaxRateBasisPoints FROM Categories WHERE Name = 'Drinks'", Ct));
        Assert.Equal(399, await db.ScalarAsync("SELECT UnitPriceCents FROM Products WHERE Barcode = '5900000000028'", Ct));
        Assert.Equal(1, await db.ScalarAsync("SELECT COUNT(*) FROM Products WHERE Name = 'Gift bag' AND CategoryId IS NULL", Ct));
        Assert.Equal(1, await db.ScalarAsync("SELECT COUNT(*) FROM AuditEntries WHERE Action = 'CompleteSale'", Ct));
        Assert.Equal(1, await db.ScalarAsync("SELECT COUNT(*) FROM LegacySales WHERE TotalPrice = '5.121' AND CashierId = 2", Ct));
    }

    [Fact]
    public async Task ImportedDatabase_IsReadableThroughTheRepositories()
    {
        await Importer.ImportAsync(LegacyPath, TargetPath, Utc, Ct);

        await using var context = new TestDatabaseView(TargetPath).NewContext();
        await using var unitOfWork = new EfUnitOfWork(context);
        var products = await new ProductRepository(context, unitOfWork).ListAsync(Ct);
        var users = await new UserRepository(context, unitOfWork).ListAsync(Ct);

        Assert.Equal(5, products.Count);
        Assert.Equal(0m, products.Single(p => p.Name == "Gift bag").TaxRate);
        Assert.Equal(["Administrator", "Cashier", "Stock clerk"], users.Select(u => u.UserName));
        Assert.All(users, u => Assert.True(u.IsActive));
    }

    [Fact]
    public async Task ImportedUser_SignsInWithTheLegacyPassword_AndGetsAPbkdf2Hash()
    {
        await Importer.ImportAsync(LegacyPath, TargetPath, Utc, Ct);
        var hasher = new LightPOS.Infrastructure.Security.Pbkdf2PasswordHasher(1_000);
        await using var app = AppHarness.Build(TargetPath, new TestCurrentUser(), hasher: hasher);

        // The fixture's documented password (tests/fixtures/legacy/README.md).
        var signIn = await app.InScopeAsync<LightPOS.Core.Application.AuthenticationService, LightPOS.Core.Application.Result<LightPOS.Core.Domain.User>>(
            s => s.SignInAsync("Administrator", "admin-fixture-1", Ct));
        var wrong = await app.InScopeAsync<LightPOS.Core.Application.AuthenticationService, LightPOS.Core.Application.Result<LightPOS.Core.Domain.User>>(
            s => s.SignInAsync("Cashier", "admin-fixture-1", Ct));

        Assert.True(signIn.IsSuccess);
        Assert.False(wrong.IsSuccess);
        await using var db = new TestDatabaseView(TargetPath);
        Assert.Equal(1, await db.ScalarAsync("SELECT COUNT(*) FROM Users WHERE UserName = 'Administrator' AND PasswordHash LIKE 'pbkdf2-sha256$1000$%'", Ct));
        Assert.Equal(2, await db.ScalarAsync("SELECT COUNT(*) FROM Users WHERE PasswordHash LIKE 'legacy-sha256$%'", Ct));
    }

    [Fact]
    public async Task LegacyLocalTimes_BecomeUtc()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("UTC+03", TimeSpan.FromHours(3), "UTC+03", "UTC+03");

        await Importer.ImportAsync(LegacyPath, TargetPath, new LegacyImportOptions(zone), Ct);

        await using var legacy = new TestDatabaseView(LegacyPath);
        await using var target = new TestDatabaseView(TargetPath);
        var legacyLocal = DateTime.Parse(await legacy.TextAsync("SELECT Time FROM UserActions ORDER BY Id LIMIT 1", Ct), System.Globalization.CultureInfo.InvariantCulture);
        var importedMs = await target.ScalarAsync("SELECT TimestampUtcMs FROM AuditEntries ORDER BY Id LIMIT 1", Ct);
        Assert.Equal(legacyLocal.AddHours(-3), DateTimeOffset.FromUnixTimeMilliseconds(importedMs).UtcDateTime);
    }

    [Fact]
    public async Task SecondRun_ChangesNothing()
    {
        await Importer.ImportAsync(LegacyPath, TargetPath, Utc, Ct);
        SqliteConnection.ClearAllPools();
        var afterFirst = Hash(TargetPath);

        var second = await Importer.ImportAsync(LegacyPath, TargetPath, Utc, Ct);

        Assert.True(second.AlreadyImported);
        SqliteConnection.ClearAllPools();
        Assert.Equal(afterFirst, Hash(TargetPath));
    }

    [Theory]
    [InlineData("backup")]
    [InlineData("users")]
    [InlineData("products")]
    [InlineData("sales")]
    [InlineData("verify")]
    public async Task InjectedFailure_LeavesNoNewDatabaseAndTheLegacyOneUsable(string failAfter)
    {
        var legacyHash = Hash(LegacyPath);
        var options = Utc with { AfterStep = step => { if (step == failAfter) throw new IOException($"Injected failure after {step}."); } };

        await Assert.ThrowsAsync<IOException>(() => Importer.ImportAsync(LegacyPath, TargetPath, options, Ct));

        Assert.False(File.Exists(TargetPath));
        Assert.False(File.Exists(TargetPath + ".importing"));
        Assert.Equal(legacyHash, Hash(LegacyPath));
        await using var legacy = new TestDatabaseView(LegacyPath);
        Assert.Equal(3, await legacy.ScalarAsync("SELECT COUNT(*) FROM Users", Ct));

        // After the failure the import can simply be run again.
        var retry = await Importer.ImportAsync(LegacyPath, TargetPath, Utc, Ct);
        Assert.Equal(retry.Legacy, retry.Imported);
    }

    [Fact]
    public async Task ANonLegacyFile_IsRejected()
    {
        await using var other = await TestDatabase.CreateAsync(Ct);

        var error = await Assert.ThrowsAsync<LegacyImportException>(() => Importer.ImportAsync(other.Path, TargetPath, Utc, Ct));

        Assert.Contains("Not a legacy", error.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(TargetPath));
    }

    [Fact]
    public async Task AnUnrelatedExistingTarget_IsLeftAlone()
    {
        await using (var existing = await TestDatabase.CreateAsync(Ct))
        {
            // Not File.Copy: the database is in WAL mode and its pooled connection is still open, so
            // part of it is in the -wal file, and a ClearAllPools of a test running in parallel can
            // checkpoint into the main file while it is copied, which gave a malformed copy in CI.
            // VACUUM INTO writes a complete, consistent copy whatever the journal and the pool do.
            await using var connection = new SqliteConnection($"Data Source={existing.Path};Pooling=False");
            await connection.OpenAsync(Ct);
            await using var vacuum = connection.CreateCommand();
            vacuum.CommandText = "VACUUM INTO $target";
            vacuum.Parameters.AddWithValue("$target", TargetPath);
            await vacuum.ExecuteNonQueryAsync(Ct);
        }

        var before = Hash(TargetPath);

        await Assert.ThrowsAsync<LegacyImportException>(() => Importer.ImportAsync(LegacyPath, TargetPath, Utc, Ct));

        Assert.Equal(before, Hash(TargetPath));
    }

    private static string Hash(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }
}

/// <summary>Queries an existing database file read-only.</summary>
internal sealed class TestDatabaseView(string path) : IAsyncDisposable
{
    public LightPosDbContext NewContext() =>
        new(new DbContextOptionsBuilder<LightPosDbContext>()
            .UseSqlite($"Data Source={path};Pooling=False").Options);

    public async Task<long> ScalarAsync(string sql, CancellationToken ct) =>
        Convert.ToInt64(await QueryAsync(sql, ct), System.Globalization.CultureInfo.InvariantCulture);

    public async Task<string> TextAsync(string sql, CancellationToken ct) => (string)(await QueryAsync(sql, ct))!;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private async Task<object?> QueryAsync(string sql, CancellationToken ct)
    {
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteScalarAsync(ct);
    }
}
