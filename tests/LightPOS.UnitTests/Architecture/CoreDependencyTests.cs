using LightPOS.Core.Domain;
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
}
