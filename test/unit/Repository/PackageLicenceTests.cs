using System.Xml.Linq;

namespace Cueline.Tests;

public sealed class PackageLicenceTests
{
    /// <summary>
    /// Why: a Windows package carries files under Microsoft's own terms, so calling it MIT would be wrong.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Only_the_Windows_packages_point_at_the_notices_instead_of_MIT()
    {
        var shared = XDocument.Load(Path.Combine(SourceTree.Root, "Directory.Build.props"));
        var project = XDocument.Load(Path.Combine(SourceTree.Root, "src", "cli", "Cueline.Cli", "Cueline.Cli.csproj"));

        Assert.Equal("MIT", Assert.Single(shared.Descendants("PackageLicenseExpression")).Value);

        var file = Assert.Single(project.Descendants("PackageLicenseFile"));
        Assert.Equal("THIRD-PARTY-NOTICES.md", file.Value);

        var group = file.Parent!;
        Assert.Equal("$(RuntimeIdentifier.StartsWith('win-'))", group.Attribute("Condition")?.Value);
        var expression = Assert.Single(project.Descendants("PackageLicenseExpression"));
        Assert.Same(group, expression.Parent);
        Assert.Empty(expression.Value);

        Assert.Contains(
            project.Descendants("None"),
            none => none.Attribute("Include")?.Value.EndsWith("THIRD-PARTY-NOTICES.md", StringComparison.Ordinal) == true
                && none.Attribute("Pack")?.Value == "true");
    }
}
