using System.Reflection;

namespace Cueline.Cli;

/// <summary>
/// The version of the Cueline packages this tool was built with, as NuGet knows them.
/// <para>
/// Not the assembly version: that is four plain numbers, so a tool packed as <c>0.2.0-preview.19</c>
/// carries <c>0.2.0.0</c>, and a scaffold that asked for <c>0.2.0</c> found nothing on a feed that holds
/// only previews (NU1102). The informational version is the package version itself, with the commit
/// after a <c>+</c> that the SDK adds; that part is dropped, since NuGet ignores it anyway and it makes
/// every build of the same version look different. A build with no version given (a local or CI build
/// that packs its own feed) is <c>1.0.0</c>, as its packages are.
/// </para>
/// </summary>
internal static class PackageVersion
{
    /// <summary>What a build is versioned when nobody gives it a version: the SDK's default.</summary>
    public const string Default = "1.0.0";

    /// <summary>The version of the Cueline packages this tool belongs to, e.g. <c>0.2.0-preview.19</c>.</summary>
    public static string Current { get; } = Of(typeof(Step).Assembly);

    /// <summary>The package version an assembly was built as.</summary>
    /// <param name="assembly">The assembly.</param>
    public static string Of(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        return From(
            assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
            assembly.GetName().Version);
    }

    /// <summary>
    /// The package version from an informational version, without its <c>+</c> metadata; the assembly
    /// version's first three numbers when there is none, and <see cref="Default"/> when there is neither.
    /// </summary>
    /// <param name="informational">The informational version, e.g. <c>0.2.0-preview.19+5f1c2e…</c>.</param>
    /// <param name="assembly">The assembly version.</param>
    public static string From(string? informational, Version? assembly)
    {
        var plain = informational?.Split('+', 2)[0].Trim();

        if (!string.IsNullOrEmpty(plain))
            return plain;

        // Build is -1 for a version written with two numbers, which ToString(3) would refuse.
        return assembly is null ? Default : $"{assembly.Major}.{assembly.Minor}.{Math.Max(assembly.Build, 0)}";
    }
}
