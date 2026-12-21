using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Cueline.Cli;

/// <summary>
/// Where the Windows desktop runtime's assemblies are, for reading a story assembly built for it.
/// <para>
/// A story of a WPF or WinForms application — or one that drives it through UI Automation — is built
/// for <c>net10.0-windows</c>, and its <c>runtimeconfig.json</c> names
/// <c>Microsoft.WindowsDesktop.App</c> beside <c>Microsoft.NETCore.App</c>. The cueline tool runs on
/// <c>Microsoft.NETCore.App</c> alone, so <c>WindowsBase</c> or <c>UIAutomationClient</c> is nowhere
/// it looks, and a story class with such a type in its signature fails to load — and vanishes from the
/// list with a warning. Reading the story needs only the assemblies, which the .NET installation
/// already has in <c>shared\Microsoft.WindowsDesktop.App\&lt;version&gt;</c>.
/// </para>
/// </summary>
internal static class WindowsDesktopRuntime
{
    /// <summary>The shared framework's name, as <c>runtimeconfig.json</c> and the <c>shared</c> folder write it.</summary>
    public const string Name = "Microsoft.WindowsDesktop.App";

    /// <summary>
    /// The version of <see cref="Name"/> the assembly's <c>runtimeconfig.json</c> asks for, or <c>null</c>
    /// when it names none, has no such file, or the file cannot be read.
    /// </summary>
    public static Version? Requested(string assemblyPath)
    {
        ArgumentNullException.ThrowIfNull(assemblyPath);

        var config = Path.ChangeExtension(assemblyPath, ".runtimeconfig.json");

        if (!File.Exists(config))
            return null;

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(config), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

            if (!document.RootElement.TryGetProperty("runtimeOptions", out var options) || options.ValueKind != JsonValueKind.Object)
                return null;

            foreach (var framework in Frameworks(options))
            {
                if (framework.ValueKind == JsonValueKind.Object
                    && framework.TryGetProperty("name", out var name)
                    && string.Equals(name.GetString(), Name, StringComparison.OrdinalIgnoreCase))
                {
                    return framework.TryGetProperty("version", out var version) && Parse(version.GetString()) is { } parsed
                        ? parsed
                        : new Version(0, 0);
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return null;

        static IEnumerable<JsonElement> Frameworks(JsonElement options)
        {
            if (options.TryGetProperty("framework", out var one))
                yield return one;

            foreach (var list in new[] { "frameworks", "includedFrameworks" })
            {
                if (options.TryGetProperty(list, out var many) && many.ValueKind == JsonValueKind.Array)
                {
                    foreach (var framework in many.EnumerateArray())
                        yield return framework;
                }
            }
        }
    }

    /// <summary>
    /// The folder of <see cref="Name"/> under <paramref name="dotnetRoot"/> for <paramref name="requested"/>:
    /// the newest installed version of the same major version, else the newest of all — or <c>null</c>
    /// when none is installed.
    /// </summary>
    public static string? Folder(string dotnetRoot, Version requested)
    {
        ArgumentNullException.ThrowIfNull(dotnetRoot);
        ArgumentNullException.ThrowIfNull(requested);

        var shared = Path.Combine(dotnetRoot, "shared", Name);

        if (!Directory.Exists(shared))
            return null;

        var installed = Directory.EnumerateDirectories(shared)
            .Select(folder => (Folder: folder, Version: Parse(Path.GetFileName(folder))))
            .Where(v => v.Version is not null)
            .OrderByDescending(v => v.Version)
            .ToList();

        return installed.Find(v => v.Version!.Major == requested.Major).Folder
            ?? installed.FirstOrDefault().Folder;
    }

    /// <summary>
    /// The .NET installation this program runs on: three folders above the runtime's own
    /// (<c>shared\Microsoft.NETCore.App\&lt;version&gt;</c>) when that is where it is; otherwise — a
    /// self-contained cueline carries its runtime beside itself — <c>DOTNET_ROOT</c>, or the default
    /// installation folder. <c>null</c> when none has a <c>shared</c> folder.
    /// </summary>
    public static string? DotnetRoot()
    {
        var runtime = Path.TrimEndingDirectorySeparator(RuntimeEnvironment.GetRuntimeDirectory());
        var candidates = new List<string?>
        {
            Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(runtime))),
            Environment.GetEnvironmentVariable("DOTNET_ROOT"),
        };

        if (OperatingSystem.IsWindows())
            candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet"));

        return candidates.FirstOrDefault(c => !string.IsNullOrEmpty(c) && Directory.Exists(Path.Combine(c, "shared")));
    }

    /// <summary>The assemblies this program's own runtime provides, by simple name, with their files.</summary>
    public static IReadOnlyDictionary<string, string> PlatformAssemblies()
    {
        var list = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? string.Empty;
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in list.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            found.TryAdd(Path.GetFileNameWithoutExtension(file), file);

        return found;
    }

    /// <summary>
    /// The file in the desktop runtime's <paramref name="folder"/> that answers <paramref name="name"/>,
    /// or <c>null</c> to leave it to this program's own runtime.
    /// <para>
    /// The runtime's own assembly wins whenever it is at least the version asked for. It loses only when
    /// it is older: Microsoft.NETCore.App carries a <c>WindowsBase</c> of its own — a small facade at
    /// version 4.0.0.0 — and a story built against WPF asks for the real one, at the desktop
    /// runtime's version.
    /// </para>
    /// </summary>
    public static string? Resolve(AssemblyName name, string folder, IReadOnlyDictionary<string, string> platform)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(platform);

        if (name.Name is not { Length: > 0 } simple)
            return null;

        var candidate = Path.Combine(folder, simple + ".dll");

        if (!File.Exists(candidate))
            return null;

        if (platform.TryGetValue(simple, out var own) && VersionOf(own) is { } ownVersion
            && (name.Version is null || ownVersion >= name.Version))
        {
            return null;
        }

        return candidate;

        static System.Version? VersionOf(string file)
        {
            try
            {
                return AssemblyName.GetAssemblyName(file).Version;
            }
            catch (Exception ex) when (ex is IOException or BadImageFormatException or UnauthorizedAccessException or ArgumentException)
            {
                return null;
            }
        }
    }

    /// <summary>A version as a folder or <c>runtimeconfig.json</c> writes it, a prerelease suffix ignored.</summary>
    private static Version? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var plain = text.Split('-', '+')[0];

        return System.Version.TryParse(plain, out var version) ? version
            : int.TryParse(plain, NumberStyles.None, CultureInfo.InvariantCulture, out var major) ? new Version(major, 0)
            : null;
    }
}
