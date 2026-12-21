using System.Reflection;

using Cueline.Cli;
using Cueline.Cli.Mcp;

namespace Cueline.Tests;

public sealed class PackageVersionTests
{
    /// <summary>
    /// Why: Cueline.Cli 0.2.0-preview.18 read its version from the assembly version, which has no room
    /// for "-preview.18", so 'cueline init' wrote Cueline 0.2.0 into the project and restore failed with
    /// NU1102 on a feed that holds only previews. The prerelease part is the package's name for itself
    /// and has to survive.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Keeps_the_prerelease_part_of_a_released_version()
    {
        Assert.Equal("0.2.0-preview.19", PackageVersion.From("0.2.0-preview.19", new Version(0, 2, 0, 0)));
    }

    /// <summary>
    /// Why: the SDK puts the commit after a '+' in the informational version. NuGet ignores it, and a
    /// version written with it into a project would differ for every commit of the same release.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Drops_the_commit_the_sdk_adds_after_a_plus()
    {
        Assert.Equal(
            "0.2.0-preview.19",
            PackageVersion.From("0.2.0-preview.19+b987e09f5c84c17f26dcc8b3b6bfa914901c10fa", new Version(0, 2, 0, 0)));
    }

    /// <summary>
    /// Why: a build with no version given — a local one, or CI's, which packs its own feed for the
    /// "every scaffold builds" job — is 1.0.0+commit, and its packages are 1.0.0. The scaffold has to
    /// keep asking for 1.0.0 there, as it did before the fix, or those projects stop restoring.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_build_with_no_version_given_asks_for_1_0_0_as_before()
    {
        Assert.Equal("1.0.0", PackageVersion.From("1.0.0+b987e09f5c84c17f26dcc8b3b6bfa914901c10fa", new Version(1, 0, 0, 0)));
    }

    /// <summary>
    /// Why: an assembly without an informational version must still give a version a project can
    /// restore, not an empty string or a crash: the assembly version's three numbers, or 1.0.0.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Falls_back_to_the_assembly_version_and_then_to_1_0_0()
    {
        Assert.Equal("2.3.4", PackageVersion.From(null, new Version(2, 3, 4, 5)));
        Assert.Equal("2.3.4", PackageVersion.From("  ", new Version(2, 3, 4, 5)));
        Assert.Equal("2.3.0", PackageVersion.From(null, new Version(2, 3)));
        Assert.Equal("1.0.0", PackageVersion.From(null, null));
    }

    /// <summary>
    /// Why: the version the tool reports and writes is the one the Cueline library was built as —
    /// its informational version, the package version — and never a shortened assembly version.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_current_version_is_the_cueline_library_s_informational_version()
    {
        var informational = typeof(Step).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

        Assert.Equal(informational.Split('+')[0], PackageVersion.Current);
        Assert.DoesNotContain("+", PackageVersion.Current, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: an agent asks the MCP server which Cueline it talks to, and the answer has to be the
    /// package version people install, prerelease included — the same one --version prints.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_mcp_server_gives_the_package_version()
    {
        var root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "cueline.json"), "{}");

        try
        {
            Assert.Equal(PackageVersion.Current, CuelineServer.Options(root).ServerInfo!.Version);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
