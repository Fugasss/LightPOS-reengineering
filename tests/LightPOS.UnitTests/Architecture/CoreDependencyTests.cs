using LightPOS.Core.Domain;
using LightPOS.Infrastructure;
using Xunit;

namespace LightPOS.UnitTests.Architecture;

public sealed class CoreDependencyTests
{
    [Fact]
    public void Core_ReferencesOnlyTheBaseClassLibrary()
    {
        var references = typeof(Permissions).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToList();

        // Dependencies point inwards: Core knows no UI, database or HTTP package.
        Assert.All(references, name => Assert.True(
            name.StartsWith("System", StringComparison.Ordinal) || name == "netstandard",
            $"LightPOS.Core references {name}"));
    }

    [Fact]
    public void Infrastructure_DependsOnCoreButNoUi()
    {
        var references = typeof(SystemClock).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToList();

        Assert.Contains("LightPOS.Core", references);
        Assert.DoesNotContain(references, name =>
            name.StartsWith("System.Windows", StringComparison.Ordinal) || name.StartsWith("LightPOS.WinForms", StringComparison.Ordinal)
            || name is "LightPOS" or "Backend" or "ModernUIDoneRight");
    }
}
