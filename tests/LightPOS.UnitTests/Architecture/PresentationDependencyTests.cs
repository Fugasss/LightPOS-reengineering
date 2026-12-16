using LightPOS.Presentation;
using Xunit;

namespace LightPOS.UnitTests.Architecture;

public sealed class PresentationDependencyTests
{
    [Fact]
    public void Presentation_DependsOnCoreOnly()
    {
        var references = typeof(INavigator).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToList();

        // WinForms -> Presentation -> Core: the presenters know no UI toolkit, database or HTTP client.
        Assert.Contains("LightPOS.Core", references);
        Assert.All(references, name => Assert.True(
            name.StartsWith("System", StringComparison.Ordinal) && !name.StartsWith("System.Windows", StringComparison.Ordinal)
            && name != "System.Net.Http"
            || name is "netstandard" or "LightPOS.Core",
            $"LightPOS.Presentation references {name}"));
    }
}
