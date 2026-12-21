using System.Runtime.InteropServices;
using System.Text.Json;

namespace Cueline.Cli.Installers;

/// <summary>
/// One copy of Playwright's driver as a build left it: <c>Microsoft.Playwright.dll</c> with its
/// <c>.playwright</c> folder beside it — the Node.js it runs on, its scripts, and the list of browser
/// builds this exact version was made for.
/// </summary>
/// <param name="Folder">The folder holding <c>Microsoft.Playwright.dll</c> and <c>.playwright</c>.</param>
/// <param name="Version">Playwright's version, e.g. <c>1.65.1</c>.</param>
/// <param name="Revision">The Chromium build that version drives, e.g. <c>1255</c>.</param>
/// <param name="BrowserVersion">That build's Chrome version, e.g. <c>159.0.8154.6</c>.</param>
internal sealed record PlaywrightDriver(string Folder, string Version, string Revision, string? BrowserVersion)
{
    /// <summary>
    /// The driver's scripts: <c>.playwright/package</c> beside a .NET build, <c>node_modules/playwright-core</c>
    /// in an npm project.
    /// </summary>
    public string Package { get; init; } = Path.Combine(Folder, ".playwright", "package");

    /// <summary>
    /// Reads the driver in <paramref name="folder"/>, or <c>null</c> when there is none — a folder
    /// that was never built, or a desktop project with no Playwright at all.
    /// </summary>
    public static PlaywrightDriver? Read(string folder)
        => ReadFrom(Path.Combine(folder, ".playwright", "package"), folder);

    /// <summary>
    /// Reads Playwright as npm installs it — <c>node_modules/playwright-core</c>, its scripts and its
    /// list of browser builds in one folder — or <c>null</c> when it is not there.
    /// </summary>
    public static PlaywrightDriver? ReadPackage(string folder)
        => ReadFrom(folder, folder) is { } driver ? driver with { Package = Path.GetFullPath(folder) } : null;

    private static PlaywrightDriver? ReadFrom(string package, string folder)
    {
        var manifest = Path.Combine(package, "package.json");
        var browsers = Path.Combine(package, "browsers.json");

        if (!File.Exists(manifest) || !File.Exists(browsers))
            return null;

        try
        {
            using var version = JsonDocument.Parse(File.ReadAllText(manifest));
            using var list = JsonDocument.Parse(File.ReadAllText(browsers));

            var chromium = list.RootElement.GetProperty("browsers").EnumerateArray()
                .FirstOrDefault(b => b.GetProperty("name").GetString() == "chromium");

            if (chromium.ValueKind != JsonValueKind.Object)
                return null;

            return new PlaywrightDriver(
                Path.GetFullPath(folder),
                version.RootElement.GetProperty("version").GetString() ?? "unknown",
                chromium.GetProperty("revision").GetString() ?? "unknown",
                chromium.TryGetProperty("browserVersion", out var v) ? v.GetString() : null);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // A driver folder somebody edited by hand. Not one to install browsers for.
            return null;
        }
    }

    /// <summary>
    /// The Node.js that ships inside the driver, for this machine. Playwright brings its own so that
    /// nobody has to install Node.js to use it from .NET.
    /// </summary>
    public string Node(IMachine machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        var arm = machine.Architecture == Architecture.Arm64;
        var platform = machine.Os switch
        {
            HostOs.Windows => "win32_x64",
            HostOs.MacOS => arm ? "darwin-arm64" : "darwin-x64",
            _ => arm ? "linux-arm64" : "linux-x64",
        };

        return Path.Combine(Folder, ".playwright", "node", platform, machine.Os == HostOs.Windows ? "node.exe" : "node");
    }
}
