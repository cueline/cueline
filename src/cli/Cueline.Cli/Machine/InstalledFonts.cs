using System.Diagnostics;
using System.Runtime.Versioning;

using Microsoft.Win32;

namespace Cueline.Cli;

/// <summary>
/// Which fonts a machine has, and which of the ones a project needs (<c>"requires.fonts"</c>) it lacks.
/// <para>
/// A missing font fails nothing: the browser quietly draws the page and every card in a fallback
/// face, and the film comes out looking wrong. That is why it is asked before recording.
/// </para>
/// <para>
/// The names are matched leniently — letters and digits only, any case, and a family is there when
/// an installed name begins with it (<c>Inter</c> is found in <c>Inter Bold (TrueType)</c> and in
/// <c>InterVariable.ttf</c>). A check that wrongly refuses a render is worse than one that now and
/// then lets a near namesake through.
/// </para>
/// </summary>
internal static class InstalledFonts
{
    /// <summary>
    /// The families of <paramref name="required"/> none of <paramref name="installed"/> is, in the
    /// order they were asked for. Blank names are skipped.
    /// </summary>
    public static IReadOnlyList<string> Missing(IReadOnlyList<string> required, IReadOnlyList<string> installed)
    {
        ArgumentNullException.ThrowIfNull(required);
        ArgumentNullException.ThrowIfNull(installed);

        var keys = installed.Select(Key).Where(k => k.Length > 0).ToList();

        return
        [
            .. required
                .Where(family => !string.IsNullOrWhiteSpace(family))
                .Select(family => family.Trim())
                .Where(family => !keys.Exists(k => k.StartsWith(Key(family), StringComparison.Ordinal)))
                .Distinct(StringComparer.OrdinalIgnoreCase),
        ];
    }

    /// <summary>A name as it is compared: its letters and digits, in lower case.</summary>
    internal static string Key(string name)
        => string.Concat(name.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    /// <summary>
    /// The faces one entry of the Windows font registry names: <c>Cambria &amp; Cambria Math (TrueType)</c>
    /// is two, without the kind in brackets.
    /// </summary>
    internal static IEnumerable<string> FromRegistryName(string value)
    {
        var bracket = value.LastIndexOf('(');
        var names = bracket > 0 ? value[..bracket] : value;

        return names.Split('&', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    /// <summary>
    /// The families <c>fc-list : family</c> printed: one line per font, several names on a line
    /// separated by commas.
    /// </summary>
    internal static IEnumerable<string> FromFontConfig(string listing)
        => listing.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SelectMany(line => line.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    /// <summary>The kinds of font file Windows installs: TrueType and OpenType, single and collections.</summary>
    internal static readonly string[] InstallableKinds = [".ttf", ".otf", ".ttc", ".otc"];

    /// <summary>
    /// Every kind of font file that counts as a font this machine has: the ones Windows installs, and
    /// the web fonts and Mac suitcases a browser or macOS reads. Only <see cref="InstallableKinds"/> are
    /// ever installed in Windows Sandbox; a family found only in the others is a warning there.
    /// </summary>
    internal static readonly string[] FileKinds = [.. InstallableKinds, ".woff", ".woff2", ".dfont"];

    /// <summary>
    /// The font files that hold <paramref name="families"/>, matched by the same lenient rule as
    /// <see cref="Missing"/>: every entry of the Windows font registry whose face begins with a family
    /// (its file in <paramref name="windowsFonts"/> unless the entry names a full path), then every
    /// loose file in the per-user font folders whose name begins with one. One file is given once —
    /// the first time it is found — and only kinds Windows can install are given.
    /// </summary>
    /// <param name="families">The families asked for: <c>"requires.fonts"</c>.</param>
    /// <param name="registered">The font registry's entries: the value's name, and the file it names.</param>
    /// <param name="windowsFonts">The folder a registry entry without a full path is in: <c>C:\Windows\Fonts</c>.</param>
    /// <param name="looseFiles">Font files in the per-user folders, registered or not.</param>
    public static IReadOnlyList<FontFile> FilesFor(
        IReadOnlyList<string> families,
        IEnumerable<(string Name, string File)> registered,
        string windowsFonts,
        IEnumerable<string> looseFiles)
    {
        ArgumentNullException.ThrowIfNull(families);
        ArgumentNullException.ThrowIfNull(registered);
        ArgumentNullException.ThrowIfNull(looseFiles);

        var wanted = families
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => (Family: f.Trim(), Key: Key(f)))
            .Where(f => f.Key.Length > 0)
            .ToList();
        var found = new List<FontFile>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(string family, string path, string name)
        {
            if (InstallableKinds.Contains(System.IO.Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)
                && seen.Add(System.IO.Path.GetFileName(path)))
            {
                found.Add(new FontFile(family, path, name));
            }
        }

        foreach (var (name, file) in registered)
        {
            if (string.IsNullOrWhiteSpace(file))
                continue;

            var faces = FromRegistryName(name).Select(Key).ToList();

            foreach (var (family, key) in wanted)
            {
                if (faces.Exists(face => face.StartsWith(key, StringComparison.Ordinal)))
                {
                    Add(family, System.IO.Path.IsPathRooted(file) ? file : System.IO.Path.Combine(windowsFonts, file), name);
                    break;
                }
            }
        }

        foreach (var file in looseFiles)
        {
            var stem = Key(System.IO.Path.GetFileNameWithoutExtension(file));

            foreach (var (family, key) in wanted)
            {
                if (stem.StartsWith(key, StringComparison.Ordinal))
                {
                    Add(family, file, RegistryName(file));
                    break;
                }
            }
        }

        return found;
    }

    /// <summary>The name a font file is registered under when nothing better is known: <c>Inter (TrueType)</c>.</summary>
    internal static string RegistryName(string file)
    {
        var extension = System.IO.Path.GetExtension(file).ToLowerInvariant();
        var kind = extension is ".otf" or ".otc" ? "OpenType" : "TrueType";

        return $"{System.IO.Path.GetFileNameWithoutExtension(file)} ({kind})";
    }

    /// <summary>
    /// The files on this machine that hold <paramref name="families"/>, or <c>null</c> where that
    /// cannot be asked (any system but Windows, or the font registry may not be read). See <see cref="FilesFor"/>.
    /// </summary>
    internal static IReadOnlyList<FontFile>? FilesOfThisMachine(IReadOnlyList<string> families)
    {
        if (!OperatingSystem.IsWindows())
            return null;

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var windowsFonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var userFonts = Path.Combine(local, "Microsoft", "Windows", "Fonts");
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        var loose = Directory.Exists(userFonts) ? Directory.EnumerateFiles(userFonts, "*", options).ToList() : [];

        return SystemRead.TryRead(RegisteredFiles, out var registered)
            ? FilesFor(families, registered, windowsFonts, loose)
            : null;
    }

    /// <summary>Every entry of the Windows font registry, for all users and for this one, with the file it names.</summary>
    [SupportedOSPlatform("windows")]
    private static List<(string Name, string File)> RegisteredFiles()
    {
        const string Fonts = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts";
        var entries = new List<(string, string)>();

        foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            using var key = hive.OpenSubKey(Fonts);

            if (key is null)
                continue;

            foreach (var name in key.GetValueNames())
            {
                if (key.GetValue(name) is string file)
                    entries.Add((name, file));
            }
        }

        return entries;
    }

    /// <summary>The fonts of this machine, or <c>null</c> when it cannot be asked.</summary>
    internal static IReadOnlyList<string>? OfThisMachine()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        if (OperatingSystem.IsWindows())
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            // Installed for everyone (HKLM) or for this user only (HKCU, files in the user's own folder).
            // Unreadable is "cannot be asked": the user's folder alone would report installed fonts as missing.
            return SystemRead.TryRead(Registered, out var registered)
                ? [.. registered, .. InFolders([Path.Combine(local, "Microsoft", "Windows", "Fonts")])]
                : null;
        }

        if (OperatingSystem.IsMacOS())
            return InFolders(["/System/Library/Fonts", "/Library/Fonts", Path.Combine(home, "Library", "Fonts")]);

        return FontConfig() ?? InFolders(
            ["/usr/share/fonts", "/usr/local/share/fonts", Path.Combine(home, ".local", "share", "fonts"), Path.Combine(home, ".fonts")]);
    }

    /// <summary>Whether this machine refuses to let its font registry be read.</summary>
    internal static bool RegistryBlocked() => OperatingSystem.IsWindows() && !SystemRead.TryRead(Registered, out _);

    /// <summary>Every face in the Windows font registry, for all users and for this one.</summary>
    [SupportedOSPlatform("windows")]
    private static List<string> Registered()
    {
        const string Fonts = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts";
        var names = new List<string>();

        foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            using var key = hive.OpenSubKey(Fonts);

            if (key is not null)
                names.AddRange(key.GetValueNames().SelectMany(FromRegistryName));
        }

        return names;
    }

    /// <summary>The file names, without their extension, of the font files under these folders.</summary>
    private static List<string> InFolders(IEnumerable<string> folders)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };

        return
        [
            .. folders
                .Where(Directory.Exists)
                .SelectMany(folder => Directory.EnumerateFiles(folder, "*", options))
                .Where(file => FileKinds.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                .Select(Path.GetFileNameWithoutExtension)
                .OfType<string>(),
        ];
    }

    /// <summary>How long <c>fc-list</c> may take after it has listed everything, before its answer is not waited for.</summary>
    private static readonly TimeSpan FontConfigTimeout = TimeSpan.FromSeconds(10);

    /// <summary>What fontconfig knows, or <c>null</c> where there is no <c>fc-list</c>.</summary>
    private static List<string>? FontConfig()
    {
        var start = ProgramStart.For("fc-list", [":", "family"]);

        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;

        try
        {
            ProgramStart.Resolve(start);

            using var process = Process.Start(start);

            if (process is null)
                return null;

            process.BeginErrorReadLine();

            var listing = process.StandardOutput.ReadToEnd();

            process.WaitForExit(FontConfigTimeout);

            return process.HasExited && process.ExitCode == 0 ? [.. FromFontConfig(listing)] : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
