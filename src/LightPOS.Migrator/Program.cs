using System.Globalization;
using System.Text.Json;
using LightPOS.Data;
using LightPOS.Data.Legacy;
using LightPOS.Infrastructure;
using Microsoft.Data.Sqlite;

// lightpos-migrate import --legacy <POS.db> [--target <LightPOS.db>] [--time-zone <id>] [--fail-after <step>]
// lightpos-migrate inspect --database <file>
// Exit codes: 0 success, 1 import or inspection failed, 2 wrong arguments.

var arguments = ParseArguments(args);
try
{
    return arguments.Command switch
    {
        "import" => await ImportAsync(arguments.Options),
        "inspect" => await InspectAsync(arguments.Options),
        _ => Usage(),
    };
}
catch (LegacyImportException e)
{
    await Console.Error.WriteLineAsync($"Import failed: {e.Message}");
    return 1;
}
catch (Exception e) when (e is IOException or SqliteException)
{
    var message = $"Failed: {e.GetType().Name}: {e.Message}";
    await Console.Error.WriteLineAsync(message);
    return 1;
}

static async Task<int> ImportAsync(IReadOnlyDictionary<string, string> options)
{
    if (!options.TryGetValue("legacy", out var legacy)) return Usage();
    var target = options.TryGetValue("target", out var t)
        ? Path.GetFullPath(t)
        : DatabaseLocation.Resolve(null, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
    var zone = options.TryGetValue("time-zone", out var zoneId) ? TimeZoneInfo.FindSystemTimeZoneById(zoneId) : TimeZoneInfo.Local;
    options.TryGetValue("fail-after", out var failAfter);

    // --fail-after exists for the rollback drill: it throws after the named step to prove that a
    // failure in the middle leaves no new database and the legacy one untouched.
    var importOptions = new LegacyImportOptions(zone, step =>
    {
        Console.WriteLine($"step done: {step}");
        if (step == failAfter) throw new IOException($"Injected failure after the step '{step}' (--fail-after).");
    });

    var report = await new LegacyImporter(new SystemClock()).ImportAsync(legacy, target, importOptions);
    Console.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine(report.AlreadyImported ? $"Already imported into {target}; nothing changed." : $"Imported into {target}.");
    return 0;
}

static async Task<int> InspectAsync(IReadOnlyDictionary<string, string> options)
{
    if (!options.TryGetValue("database", out var path)) return Usage();
    if (!File.Exists(path)) throw new IOException($"{path} does not exist.");
    await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
    await connection.OpenAsync();
    await using var tables = connection.CreateCommand();
    tables.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
    var names = new List<string>();
    await using (var reader = await tables.ExecuteReaderAsync())
        while (await reader.ReadAsync()) names.Add(reader.GetString(0));
    foreach (var name in names)
    {
        await using var count = connection.CreateCommand();
        count.CommandText = $"SELECT COUNT(*) FROM \"{name.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        var rows = await count.ExecuteScalarAsync();
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{name} = {rows}"));
    }

    return 0;
}

static int Usage()
{
    Console.Error.WriteLine("Usage: lightpos-migrate import --legacy <POS.db> [--target <LightPOS.db>] [--time-zone <id>] [--fail-after <step>]");
    Console.Error.WriteLine("       lightpos-migrate inspect --database <file>");
    return 2;
}

static (string Command, IReadOnlyDictionary<string, string> Options) ParseArguments(string[] args)
{
    var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 1; i + 1 < args.Length; i += 2)
        if (args[i].StartsWith("--", StringComparison.Ordinal)) options[args[i][2..]] = args[i + 1];
    return (args.Length > 0 ? args[0] : string.Empty, options);
}
