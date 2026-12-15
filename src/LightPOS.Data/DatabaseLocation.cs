namespace LightPOS.Data;

/// <summary>
/// Where the database file lives. The configuration key <see cref="ConfigurationKey"/> (environment
/// variable <c>Database__Path</c>, command line <c>--Database:Path=...</c> or appsettings.json)
/// overrides the default, <c>%LOCALAPPDATA%\LightPOS\LightPOS.db</c>. Never the folder of the
/// executable, which may be read-only or a temporary extraction folder.
/// </summary>
public static class DatabaseLocation
{
    public const string ConfigurationKey = "Database:Path";

    public const string FileName = "LightPOS.db";

    public static string DefaultPath(string localApplicationData) =>
        Path.Combine(localApplicationData, "LightPOS", FileName);

    /// <summary>Returns the full path of the database and creates its folder.</summary>
    public static string Resolve(string? configuredPath, string localApplicationData)
    {
        var path = string.IsNullOrWhiteSpace(configuredPath)
            ? DefaultPath(localApplicationData)
            : Path.GetFullPath(Environment.ExpandEnvironmentVariables(configuredPath.Trim()));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }
}
