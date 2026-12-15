using LightPOS.Data;
using Xunit;

namespace LightPOS.IntegrationTests;

public sealed class DatabaseLocationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "lightpos-location", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void WithoutConfiguration_UsesTheLocalApplicationDataFolder(string? configured)
    {
        var path = DatabaseLocation.Resolve(configured, _root);

        Assert.Equal(Path.Combine(_root, "LightPOS", "LightPOS.db"), path);
        Assert.True(Directory.Exists(Path.Combine(_root, "LightPOS")));
    }

    [Fact]
    public void ConfiguredPath_WinsAndItsFolderIsCreated()
    {
        var configured = Path.Combine(_root, "custom", "shop.db");

        var path = DatabaseLocation.Resolve(configured, Path.Combine(_root, "unused"));

        Assert.Equal(configured, path);
        Assert.True(Directory.Exists(Path.Combine(_root, "custom")));
        Assert.False(Directory.Exists(Path.Combine(_root, "unused")));
    }
}
