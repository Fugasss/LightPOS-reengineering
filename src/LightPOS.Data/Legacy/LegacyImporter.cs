using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using LightPOS.Core.Abstractions;
using LightPOS.Core.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LightPOS.Data.Legacy;

public sealed class LegacyImportException(string message, Exception? inner = null) : Exception(message, inner);

/// <param name="LegacyTimeZone">The zone the legacy application wrote its local times in.</param>
/// <param name="AfterStep">Called after each import step with its name; drills and tests throw from it to inject a failure.</param>
public sealed record LegacyImportOptions(TimeZoneInfo LegacyTimeZone, Action<string>? AfterStep = null);

public sealed record LegacyImportCounts(int Users, int Categories, int Products, int AuditEntries, int Sales, decimal ProductPriceSum, decimal SaleTotalSum);

public sealed record LegacyImportReport(
    bool AlreadyImported,
    string SourceSha256,
    string? BackupPath,
    LegacyImportCounts Legacy,
    LegacyImportCounts Imported,
    int CustomersNotImported,
    IReadOnlyList<string> Warnings);

/// <summary>
/// Imports a database of the legacy application (NHibernate schema) into a new database.
/// The legacy file is only ever opened read-only. Steps: detect the schema, back it up and verify
/// the copy, import into a new temporary file inside one transaction, compare counts and sums, and
/// only then move the new file into place. A second run with the same source changes nothing.
/// </summary>
public sealed class LegacyImporter(IClock clock)
{
    public const string PasswordHashPrefix = "legacy-sha256$";

    private static readonly string[] RequiredTables = ["Users", "Categories", "Products", "UserActions", "Sales"];

    public async Task<LegacyImportReport> ImportAsync(string legacyPath, string targetPath, LegacyImportOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        legacyPath = Path.GetFullPath(legacyPath);
        targetPath = Path.GetFullPath(targetPath);
        if (!File.Exists(legacyPath)) throw new LegacyImportException($"The legacy database {legacyPath} does not exist.");
        var sourceHash = await Sha256Async(legacyPath, cancellationToken).ConfigureAwait(false);

        await using (var legacy = await OpenReadOnlyAsync(legacyPath, cancellationToken).ConfigureAwait(false))
            await DetectAsync(legacy, cancellationToken).ConfigureAwait(false);

        if (File.Exists(targetPath))
        {
            if (await WasImportedAsync(targetPath, sourceHash, cancellationToken).ConfigureAwait(false))
            {
                var counts = await CountTargetAsync(targetPath, cancellationToken).ConfigureAwait(false);
                return new LegacyImportReport(true, sourceHash, null, counts, counts, 0, []);
            }

            throw new LegacyImportException($"{targetPath} already exists and was not made from this legacy database; it is left alone.");
        }

        var backupPath = await BackupAsync(legacyPath, targetPath, sourceHash, cancellationToken).ConfigureAwait(false);
        options.AfterStep?.Invoke("backup");

        var temporaryPath = targetPath + ".importing";
        DeleteIfExists(temporaryPath);
        try
        {
            var warnings = new List<string>();
            await CreateSchemaAsync(temporaryPath, cancellationToken).ConfigureAwait(false);
            LegacyImportCounts legacyCounts;
            int customers;
            await using (var legacy = await OpenReadOnlyAsync(legacyPath, cancellationToken).ConfigureAwait(false))
            {
                legacyCounts = await CountLegacyAsync(legacy, cancellationToken).ConfigureAwait(false);
                customers = (int)await ScalarAsync(legacy, "SELECT COUNT(*) FROM Customers", cancellationToken, optional: true).ConfigureAwait(false);
                await CopyAsync(legacy, temporaryPath, sourceHash, Path.GetFileName(legacyPath), options, warnings, legacyCounts, cancellationToken).ConfigureAwait(false);
            }

            var imported = await CountTargetAsync(temporaryPath, cancellationToken).ConfigureAwait(false);
            Verify(legacyCounts, imported, warnings);
            options.AfterStep?.Invoke("verify");

            if (await Sha256Async(legacyPath, cancellationToken).ConfigureAwait(false) != sourceHash)
                throw new LegacyImportException("The legacy database changed during the import.");

            SqliteConnection.ClearAllPools();
            File.Move(temporaryPath, targetPath);
            if (customers > 0)
                warnings.Add($"{customers} customer record(s) not imported: the new application has no customers; legacy sales keep only their totals.");
            return new LegacyImportReport(false, sourceHash, backupPath, legacyCounts, imported, customers, warnings);
        }
        catch
        {
            SqliteConnection.ClearAllPools();
            DeleteIfExists(temporaryPath);
            throw;
        }
    }

    private static async Task<SqliteConnection> OpenReadOnlyAsync(string path, CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        return connection;
    }

    private static async Task DetectAsync(SqliteConnection legacy, CancellationToken cancellationToken)
    {
        foreach (var table in RequiredTables)
        {
            if (await ScalarAsync(legacy, $"SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '{table}'", cancellationToken).ConfigureAwait(false) == 0)
                throw new LegacyImportException($"Not a legacy LightPOS database: the table {table} is missing.");
        }

        if (await ScalarAsync(legacy, "SELECT COUNT(*) FROM pragma_table_info('Users') WHERE name IN ('HashedPassword','Salt')", cancellationToken).ConfigureAwait(false) != 2)
            throw new LegacyImportException("Not a legacy LightPOS database: Users has no HashedPassword and Salt.");
    }

    private async Task<string> BackupAsync(string legacyPath, string targetPath, string sourceHash, CancellationToken cancellationToken)
    {
        var folder = Path.Combine(Path.GetDirectoryName(targetPath)!, "backups");
        Directory.CreateDirectory(folder);
        var backupPath = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(legacyPath)}-{clock.UtcNow:yyyyMMddHHmmss}-{sourceHash[..8]}.db");
        File.Copy(legacyPath, backupPath, overwrite: true);
        if (await Sha256Async(backupPath, cancellationToken).ConfigureAwait(false) != sourceHash)
            throw new LegacyImportException($"The backup {backupPath} does not match the legacy database.");
        return backupPath;
    }

    private static async Task CreateSchemaAsync(string path, CancellationToken cancellationToken)
    {
        await using var context = new LightPosDbContext(new DbContextOptionsBuilder<LightPosDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options);
        await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task CopyAsync(SqliteConnection legacy, string targetPath, string sourceHash, string sourceName, LegacyImportOptions options,
        List<string> warnings, LegacyImportCounts legacyCounts, CancellationToken cancellationToken)
    {
        await using var target = new SqliteConnection($"Data Source={targetPath};Pooling=False;Foreign Keys=True");
        await target.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = (SqliteTransaction)await target.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        await CopyUsersAsync(legacy, target, transaction, warnings, cancellationToken).ConfigureAwait(false);
        options.AfterStep?.Invoke("users");
        await CopyCategoriesAsync(legacy, target, transaction, warnings, cancellationToken).ConfigureAwait(false);
        options.AfterStep?.Invoke("categories");
        await CopyProductsAsync(legacy, target, transaction, warnings, cancellationToken).ConfigureAwait(false);
        options.AfterStep?.Invoke("products");
        await CopyAuditAsync(legacy, target, transaction, options.LegacyTimeZone, cancellationToken).ConfigureAwait(false);
        options.AfterStep?.Invoke("audit");
        await CopySalesAsync(legacy, target, transaction, cancellationToken).ConfigureAwait(false);
        options.AfterStep?.Invoke("sales");

        await ExecuteAsync(target, transaction,
            "INSERT INTO LegacyImports (SourceSha256, SourceFileName, ImportedAtUtcMs, Report) VALUES ($hash, $name, $at, $report)",
            cancellationToken, ("$hash", sourceHash), ("$name", sourceName), ("$at", Units.ToUnixMs(clock.UtcNow)),
            ("$report", JsonSerializer.Serialize(new { legacyCounts, warnings }))).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task CopyUsersAsync(SqliteConnection legacy, SqliteConnection target, SqliteTransaction tx, List<string> warnings, CancellationToken ct)
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await foreach (var row in ReadAsync(legacy, "SELECT UserId, UserName, HashedPassword, Salt, Permissions FROM Users ORDER BY UserId", ct).ConfigureAwait(false))
        {
            var id = Convert.ToInt32(row[0], CultureInfo.InvariantCulture);
            var name = (row[1] as string)?.Trim();
            if (string.IsNullOrEmpty(name)) { name = $"user-{id}"; warnings.Add($"User {id} had no name and is imported as {name}."); }
            var unique = name;
            for (var n = 2; !taken.Add(unique); n++) unique = $"{name} ({n})";
            if (unique != name) warnings.Add($"User {id} '{name}' is imported as '{unique}': user names are unique ignoring case.");
            // The legacy hash is one round of SHA-256 over salt + password; the password hasher accepts
            // it once and replaces it after the next successful sign-in (phase 7).
            var hash = $"{PasswordHashPrefix}{row[3]}${row[2]}";
            await ExecuteAsync(target, tx, "INSERT INTO Users (Id, UserName, PasswordHash, Permissions, IsActive) VALUES ($id, $name, $hash, $perm, 1)", ct,
                ("$id", id), ("$name", unique), ("$hash", hash), ("$perm", Convert.ToInt32(row[4], CultureInfo.InvariantCulture) & (int)Permissions.All)).ConfigureAwait(false);
        }
    }

    private static async Task CopyCategoriesAsync(SqliteConnection legacy, SqliteConnection target, SqliteTransaction tx, List<string> warnings, CancellationToken ct)
    {
        await foreach (var row in ReadAsync(legacy, "SELECT Id, Name, Tax FROM Categories ORDER BY Id", ct).ConfigureAwait(false))
        {
            var id = Convert.ToInt32(row[0], CultureInfo.InvariantCulture);
            var name = string.IsNullOrWhiteSpace(row[1] as string) ? $"Category {id}" : ((string)row[1]!).Trim();
            var tax = ToDecimal(row[2]);
            if (tax is < 0m or >= 1m) { warnings.Add($"Category {id} '{name}' had the tax rate {tax}, outside 0 to 1; imported as 0."); tax = 0m; }
            var rounded = decimal.Round(tax, 4, MidpointRounding.AwayFromZero);
            if (rounded != tax) warnings.Add($"Category {id} '{name}': tax rate {tax} rounded to {rounded}.");
            await ExecuteAsync(target, tx, "INSERT INTO Categories (Id, Name, TaxRateBasisPoints) VALUES ($id, $name, $tax)", ct,
                ("$id", id), ("$name", name), ("$tax", Units.ToBasisPoints(rounded))).ConfigureAwait(false);
        }
    }

    private static async Task CopyProductsAsync(SqliteConnection legacy, SqliteConnection target, SqliteTransaction tx, List<string> warnings, CancellationToken ct)
    {
        await foreach (var row in ReadAsync(legacy, "SELECT Id, Barcode, Name, UnitPrice, Category_id FROM Products ORDER BY Id", ct).ConfigureAwait(false))
        {
            var id = Convert.ToInt32(row[0], CultureInfo.InvariantCulture);
            var barcode = string.IsNullOrWhiteSpace(row[1] as string) ? $"LEGACY-{id}" : ((string)row[1]!).Trim();
            if (barcode == $"LEGACY-{id}") warnings.Add($"Product {id} had no barcode and is imported with {barcode}.");
            var name = string.IsNullOrWhiteSpace(row[2] as string) ? $"Product {id}" : ((string)row[2]!).Trim();
            var price = decimal.Round(ToDecimal(row[3]), 2, MidpointRounding.AwayFromZero);
            if (price != ToDecimal(row[3])) warnings.Add($"Product {id} '{name}': price {ToDecimal(row[3])} rounded to {price}.");
            if (price <= 0m) throw new LegacyImportException($"Product {id} '{name}' has the price {price}; prices must be positive. Fix it in the legacy application first.");
            await ExecuteAsync(target, tx, "INSERT INTO Products (Id, Barcode, Name, UnitPriceCents, CategoryId) VALUES ($id, $barcode, $name, $price, $category)", ct,
                ("$id", id), ("$barcode", barcode), ("$name", name), ("$price", Units.ToCents(price)), ("$category", row[4] ?? DBNull.Value)).ConfigureAwait(false);
        }
    }

    private static async Task CopyAuditAsync(SqliteConnection legacy, SqliteConnection target, SqliteTransaction tx, TimeZoneInfo zone, CancellationToken ct)
    {
        await foreach (var row in ReadAsync(legacy, "SELECT Id, Event, Description, Time, User_id FROM UserActions ORDER BY Id", ct).ConfigureAwait(false))
        {
            // The legacy enum is closed; another value means a damaged file, which is not guessed at.
            var action = MapEvent(row[1] as string)
                ?? throw new LegacyImportException($"Audit record {row[0]} has the unknown event '{row[1]}'.");

            var local = DateTime.Parse((string)row[3]!, CultureInfo.InvariantCulture, DateTimeStyles.None);
            var utc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), zone);
            var description = (row[2] as string) ?? string.Empty;
            if (row[1] is "DeleteUser") description = $"legacy DeleteUser: {description}";
            await ExecuteAsync(target, tx, "INSERT INTO AuditEntries (TimestampUtcMs, UserId, Action, Description) VALUES ($at, $user, $action, $description)", ct,
                ("$at", new DateTimeOffset(utc).ToUnixTimeMilliseconds()), ("$user", row[4] ?? DBNull.Value), ("$action", action.ToString()), ("$description", description)).ConfigureAwait(false);
        }
    }

    private static async Task CopySalesAsync(SqliteConnection legacy, SqliteConnection target, SqliteTransaction tx, CancellationToken ct)
    {
        await foreach (var row in ReadAsync(legacy, "SELECT Id, TotalPrice, PaidPrice, ChangePrice, User_id FROM Sales ORDER BY Id", ct).ConfigureAwait(false))
        {
            await ExecuteAsync(target, tx, "INSERT INTO LegacySales (LegacySaleId, CashierId, TotalPrice, PaidPrice, ChangePrice) VALUES ($id, $user, $total, $paid, $change)", ct,
                ("$id", row[0]!), ("$user", row[4] ?? DBNull.Value), ("$total", Text(row[1])), ("$paid", Text(row[2])), ("$change", Text(row[3]))).ConfigureAwait(false);
        }
    }

    private static AuditAction? MapEvent(string? legacyEvent) => legacyEvent switch
    {
        "Login" => AuditAction.Login,
        "LogOut" => AuditAction.LogOut,
        "UserSale" => AuditAction.CompleteSale,
        "CreateUser" => AuditAction.CreateUser,
        "ModifyUser" => AuditAction.ModifyUser,
        "DeleteUser" => AuditAction.DeactivateUser,
        "CreateCategory" => AuditAction.CreateCategory,
        "EditCategory" => AuditAction.EditCategory,
        "RemoveCategory" => AuditAction.RemoveCategory,
        "CreateProduct" => AuditAction.CreateProduct,
        "EditProduct" => AuditAction.EditProduct,
        "RemoveProduct" => AuditAction.RemoveProduct,
        _ => null,
    };

    private static async Task<LegacyImportCounts> CountLegacyAsync(SqliteConnection legacy, CancellationToken ct)
    {
        decimal prices = 0m, totals = 0m;
        await foreach (var row in ReadAsync(legacy, "SELECT UnitPrice FROM Products", ct).ConfigureAwait(false)) prices += decimal.Round(ToDecimal(row[0]), 2, MidpointRounding.AwayFromZero);
        await foreach (var row in ReadAsync(legacy, "SELECT TotalPrice FROM Sales", ct).ConfigureAwait(false)) totals += ToDecimal(row[0]);
        return new LegacyImportCounts(
            (int)await ScalarAsync(legacy, "SELECT COUNT(*) FROM Users", ct).ConfigureAwait(false),
            (int)await ScalarAsync(legacy, "SELECT COUNT(*) FROM Categories", ct).ConfigureAwait(false),
            (int)await ScalarAsync(legacy, "SELECT COUNT(*) FROM Products", ct).ConfigureAwait(false),
            (int)await ScalarAsync(legacy, "SELECT COUNT(*) FROM UserActions", ct).ConfigureAwait(false),
            (int)await ScalarAsync(legacy, "SELECT COUNT(*) FROM Sales", ct).ConfigureAwait(false),
            prices, totals);
    }

    private static async Task<LegacyImportCounts> CountTargetAsync(string path, CancellationToken ct)
    {
        await using var target = await OpenReadOnlyAsync(path, ct).ConfigureAwait(false);
        decimal totals = 0m;
        await foreach (var row in ReadAsync(target, "SELECT TotalPrice FROM LegacySales", ct).ConfigureAwait(false))
            totals += decimal.Parse((string)row[0]!, NumberStyles.Float, CultureInfo.InvariantCulture);
        return new LegacyImportCounts(
            (int)await ScalarAsync(target, "SELECT COUNT(*) FROM Users", ct).ConfigureAwait(false),
            (int)await ScalarAsync(target, "SELECT COUNT(*) FROM Categories", ct).ConfigureAwait(false),
            (int)await ScalarAsync(target, "SELECT COUNT(*) FROM Products", ct).ConfigureAwait(false),
            (int)await ScalarAsync(target, "SELECT COUNT(*) FROM AuditEntries", ct).ConfigureAwait(false),
            (int)await ScalarAsync(target, "SELECT COUNT(*) FROM LegacySales", ct).ConfigureAwait(false),
            Units.FromCents(await ScalarAsync(target, "SELECT COALESCE(SUM(UnitPriceCents), 0) FROM Products", ct).ConfigureAwait(false)),
            totals);
    }

    private static void Verify(LegacyImportCounts legacy, LegacyImportCounts imported, List<string> warnings)
    {
        if (legacy != imported)
            throw new LegacyImportException($"The import does not match the legacy database: legacy {legacy}, imported {imported}. Warnings: {string.Join(" ", warnings)}");
    }

    private static async Task<bool> WasImportedAsync(string targetPath, string sourceHash, CancellationToken ct)
    {
        await using var target = await OpenReadOnlyAsync(targetPath, ct).ConfigureAwait(false);
        if (await ScalarAsync(target, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'LegacyImports'", ct).ConfigureAwait(false) == 0) return false;
        await using var command = target.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM LegacyImports WHERE SourceSha256 = $hash";
        command.Parameters.AddWithValue("$hash", sourceHash);
        return Convert.ToInt64(await command.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture) > 0;
    }

    private static async IAsyncEnumerable<object?[]> ReadAsync(SqliteConnection connection, string sql, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            var values = new object?[reader.FieldCount];
            for (var i = 0; i < values.Length; i++) values[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            yield return values;
        }
    }

    private static async Task<long> ScalarAsync(SqliteConnection connection, string sql, CancellationToken ct, bool optional = false)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        try
        {
            return Convert.ToInt64(await command.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
        }
        catch (SqliteException) when (optional)
        {
            return 0;
        }
    }

    private static async Task ExecuteAsync(SqliteConnection connection, SqliteTransaction transaction, string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    // The legacy schema stored money and tax as REAL (binary floating point); converting through
    // double keeps the decimal digits the legacy code wrote, such as 3.99.
    private static decimal ToDecimal(object? value) => value switch
    {
        null => 0m,
        double d => Convert.ToDecimal(d),
        long l => l,
        string s => decimal.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture),
        _ => Convert.ToDecimal(value, CultureInfo.InvariantCulture),
    };

    private static string Text(object? value) => ToDecimal(value).ToString(CultureInfo.InvariantCulture);

    private static async Task<string> Sha256Async(string path, CancellationToken ct)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false));
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }
}
