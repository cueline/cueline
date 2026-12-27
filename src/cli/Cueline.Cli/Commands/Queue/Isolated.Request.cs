using Cueline.Artifacts;
using Cueline.Cli.Installers;
using Cueline.Cli.Sandbox;
using Cueline.Render;

namespace Cueline.Cli.Commands;

internal static partial class Isolated
{
    /// <summary>
    /// What to play inside the Sandbox: the measuring run when the story's timings are missing or
    /// stale, then the recording — once per language for a story whose interface is translated.
    /// </summary>
    internal static List<SandboxPlay> Plays(Workspace workspace, FoundStory story, Language? language, bool measure)
    {
        var folder = workspace.ArtifactsFor(story.Story.Slug);
        var plays = new List<SandboxPlay>();

        if (measure && ActionsFile.TryRead(folder, ActionsFile.Fingerprint(folder)) is null)
            plays.Add(Play(workspace, story, null, RunKind.Measure));

        if (story.Story.PerLanguage)
        {
            foreach (var spoken in language is { } only ? [only.Value] : story.Story.Languages)
                plays.Add(Play(workspace, story, spoken, RunKind.Record));
        }
        else
        {
            plays.Add(Play(workspace, story, null, RunKind.Record));
        }

        return plays;
    }

    private static SandboxPlay Play(Workspace workspace, FoundStory story, string? language, RunKind kind)
    {
        var host = TestRunner.Detect(workspace.AssemblyPath);
        var commands = TestRunner.Commands(host, workspace.AssemblyPath, story.Type.FullName!, workspace.Root)
            .Select(c => SandboxPlan.Translate(c, workspace.AssemblyPath, workspace.Root))
            .ToList();

        return new SandboxPlay(kind, language, TestRunner.EvidenceFor(workspace.ArtifactsFor(story.Story.Slug), language, kind), commands);
    }

    /// <summary>Whether the story records a desktop application: its build carries Cueline.Desktop. Never a story played through "test.command".</summary>
    internal static bool IsDesktop(Workspace workspace)
        => workspace.AssemblyFile is { } assembly && File.Exists(Path.Combine(Path.GetDirectoryName(assembly)!, "Cueline.Desktop.dll"));

    /// <summary>The installers "sandbox.installers" names, each found and of a kind the bootstrap can run.</summary>
    internal static List<SandboxInstaller> Installers(Workspace workspace)
        => [.. workspace.Config.Sandbox.Installers.Select(entry => Installer(workspace.Paths, entry))];

    /// <summary>One installer, refused when it is missing or of a kind the bootstrap cannot run unattended.</summary>
    internal static SandboxInstaller Installer(ProjectPaths paths, SandboxInstallerEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.Path))
            throw new RenderException("\"sandbox.installers\" has an entry without a \"path\".");

        var path = paths.Resolve(entry.Path);

        if (!File.Exists(path))
            throw new RenderException($"\"sandbox.installers\" names '{entry.Path}', which is not a file: {path}.");

        if (!InstallerKinds.Contains(Path.GetExtension(path).ToLowerInvariant()))
            throw new RenderException(
                $"\"sandbox.installers\" names '{entry.Path}'. Cueline runs {string.Join(", ", InstallerKinds)} installers in the Sandbox; " +
                "wrap anything else in a .ps1.");

        if (Path.GetExtension(path).Equals(".reg", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(entry.Args))
            throw new RenderException($"\"sandbox.installers\" gives '{entry.Path}' \"args\", but a .reg file is imported with reg import and takes none.");

        return new SandboxInstaller(path, entry.Args);
    }

    /// <summary>The project's own folders, <c>"sandbox.folders"</c>, each checked. See <see cref="SandboxPlan.SharedFolders"/>.</summary>
    internal static IReadOnlyList<MappedFolder> SharedFolders(Workspace workspace)
        => SandboxPlan.SharedFolders(workspace.Paths, workspace.Config.Sandbox.Folders);

    /// <summary>
    /// The variables Cueline itself sets inside the Sandbox, or Windows needs to run anything at all:
    /// <c>"sandbox.env"</c> may not set them, because for the whole machine it would replace them.
    /// </summary>
    internal static readonly string[] ReservedVariables =
        ["PATH", "DOTNET_ROOT", "PLAYWRIGHT_BROWSERS_PATH", "ComSpec", "SystemRoot", "windir", "PSModulePath"];

    /// <summary>
    /// <c>"sandbox.env"</c>, refused when a name could not be a variable, or is one Cueline or Windows
    /// sets (<see cref="ReservedVariables"/>, and every <c>CUELINE_</c> one): set for the whole machine,
    /// it would replace theirs.
    /// </summary>
    internal static void MachineVariables(IReadOnlyDictionary<string, string> variables)
    {
        ArgumentNullException.ThrowIfNull(variables);

        foreach (var name in variables.Keys)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Contains('=', StringComparison.Ordinal))
                throw new RenderException($"\"sandbox.env\" has a variable named '{name}', which no environment variable can be called.");

            if (name.Equals("PATH", StringComparison.OrdinalIgnoreCase))
                throw new RenderException(
                    $"\"sandbox.env\" sets {name}: PATH would replace the Sandbox's own for the whole machine. " +
                    "Put the folders a program needs into \"sandbox.folders\" and start it by its full path.");

            if (ReservedVariables.Contains(name, StringComparer.OrdinalIgnoreCase)
                || name.StartsWith("CUELINE_", StringComparison.OrdinalIgnoreCase))
            {
                throw new RenderException(
                    $"\"sandbox.env\" sets {name}, which Cueline or Windows sets inside the Sandbox itself; " +
                    "for the whole machine it would replace theirs. Leave it out.");
            }
        }
    }

    /// <summary>
    /// The font files of <c>"requires.fonts"</c> to copy into the Sandbox — never one in this machine's
    /// own Windows font folder: the Sandbox runs this machine's Windows build, so those are there
    /// already, and Windows' own files cannot be written over. Nothing here stops a run: a font this
    /// machine lacks is the check before the render's to report, and one whose files cannot be found
    /// (or a machine that cannot say) is a warning in <paramref name="warnings"/>.
    /// </summary>
    internal static IReadOnlyList<SandboxFont> Fonts(Workspace workspace, IMachine machine, ICollection<string> warnings)
        => Fonts(workspace.Config.Requires.Fonts, machine, warnings);

    /// <inheritdoc cref="Fonts(Workspace, IMachine, ICollection{string})"/>
    internal static IReadOnlyList<SandboxFont> Fonts(IReadOnlyList<string> required, IMachine machine, ICollection<string>? warnings = null)
        => Fonts(required, machine, Environment.GetFolderPath(Environment.SpecialFolder.Fonts), warnings ?? []);

    /// <inheritdoc cref="Fonts(Workspace, IMachine, ICollection{string})"/>
    /// <param name="required">The families of <c>"requires.fonts"</c>.</param>
    /// <param name="machine">This machine.</param>
    /// <param name="windowsFonts">This machine's Windows font folder, whose files are never copied.</param>
    /// <param name="warnings">Where a font that will not be installed is said.</param>
    internal static IReadOnlyList<SandboxFont> Fonts(IReadOnlyList<string> required, IMachine machine, string windowsFonts, ICollection<string> warnings)
    {
        ArgumentNullException.ThrowIfNull(required);
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(warnings);

        var families = required
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => f.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (families.Count == 0)
            return [];

        if (machine.FontFiles(families) is not { } listed)
        {
            warnings.Add(machine.FontsBlocked()
                ? $"reading the fonts was blocked, so no font of \"requires.fonts\" is installed in the Sandbox. {Doctor.BlockedHint}"
                : $"which files hold the fonts of \"requires.fonts\" cannot be asked on this machine, so none is installed in the Sandbox");

            return [];
        }

        var missing = Doctor.MissingFonts(families, machine);
        var files = listed.Where(f => File.Exists(f.Path)).ToList();

        foreach (var family in families)
        {
            // Missing here: the check before the render says so, with how to install it.
            if (missing?.Contains(family, StringComparer.OrdinalIgnoreCase) == true)
                continue;

            if (!files.Exists(f => f.Family.Equals(family, StringComparison.OrdinalIgnoreCase)))
                warnings.Add(
                    $"no font file of \"{family}\" (\"requires.fonts\") was found to install in the Sandbox " +
                    "(.ttf, .otf, .ttc or .otc, in the Windows font registry or your own font folder): it may be drawn in another face there");
        }

        return [.. files.Where(f => !Within(f.Path, windowsFonts)).Select(f => new SandboxFont(f.Path, f.Name))];

        static bool Within(string path, string folder)
            => folder.Length > 0
                && Path.GetFullPath(path).StartsWith(
                    Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar,
                    ProjectPaths.PathComparison);
    }

    private static SandboxRequest Request(Workspace workspace, Story story, IReadOnlyList<SandboxPlay> plays, IMachine machine, bool viaLogon, ICollection<string> warnings)
    {
        var output = Path.GetDirectoryName(workspace.AssemblyPath)!;
        var desktop = IsDesktop(workspace);
        var configFile = Path.Combine(workspace.Root, ProjectConfig.FileName);

        // The window the Sandbox opens fits the story's own picture, and its own Sandbox settings: its
        // line and its [CuelineSetting]s laid over the file, as the test inside lays them.
        var config = workspace.ConfigFor(new ConfigScope(story.Line, story.Settings.Count > 0 ? story.Settings : null));

        return new SandboxRequest(
            workspace.Paths,
            File.Exists(configFile) ? File.ReadAllText(configFile) : null,
            workspace.AssemblyPath,
            story.Slug,
            plays,
            Tools(machine, output, desktop),
            Installers(workspace),
            config.Sandbox,
            desktop ? Screen(config) : null,
            viaLogon,
            SharedFolders(workspace),
            Fonts(workspace, machine, warnings));
    }

    /// <summary>The Sandbox desktop a desktop story's picture needs, its window placed as on this machine.</summary>
    private static (int Width, int Height) Screen(ProjectConfig config)
        => (Doctor.DesktopLeft + config.Capture.RecordedWidth + (2 * Doctor.DesktopMargin),
            Doctor.DesktopTop + config.Capture.RecordedHeight + (2 * Doctor.DesktopMargin));

    /// <summary>
    /// What this machine lends the Sandbox: its .NET always, ffmpeg for a desktop story (which ffmpeg
    /// records), and Playwright's browser for a web story. Each one missing is said with its fix.
    /// <para>
    /// The folders the programs really are in, not the links to them: winget puts a link to ffmpeg in
    /// <c>WinGet\Links</c>, and a link lent to the Sandbox points at a folder the Sandbox does not have.
    /// </para>
    /// </summary>
    internal static SandboxTools Tools(IMachine machine, string output, bool desktop)
    {
        var dotnet = DotnetRoot(machine)
            ?? throw new RenderException("The .NET the story runs on was not found on this machine (no dotnet on the PATH, no DOTNET_ROOT).");

        string? ffmpeg = null;

        if (desktop)
        {
            ffmpeg = Ffmpeg.Locate(machine) is { } found
                ? Path.GetDirectoryName(Target(found))
                : throw new RenderException($"Recording a desktop application needs ffmpeg, in the Sandbox too. Run: {Doctor.InstallFfmpeg}");
        }

        string? browsers = null;

        if (PlaywrightDriver.Read(output) is { } driver)
        {
            browsers = Browsers.Installed(machine, driver)
                ? Browsers.Store(machine, driver)
                : throw new RenderException($"The browser this story's Playwright drives is not installed, so it cannot be lent to the Sandbox. Run: {Doctor.InstallBrowsers}");
        }

        return new SandboxTools(dotnet, ffmpeg, browsers);
    }

    /// <summary>The .NET installation folder: <c>DOTNET_ROOT</c> when set, otherwise where <c>dotnet</c> on the PATH really is.</summary>
    internal static string? DotnetRoot(IMachine machine)
    {
        if (machine.Environment("DOTNET_ROOT") is { Length: > 0 } root && Directory.Exists(root))
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));

        return machine.Which("dotnet") is { } dotnet ? Path.GetDirectoryName(Target(dotnet)) : null;
    }

    /// <summary>The file a path names after every link is followed, or the path itself when it is no link.</summary>
    internal static string Target(string path)
    {
        var full = Path.GetFullPath(path);

        try
        {
            return File.Exists(full) && new FileInfo(full).ResolveLinkTarget(returnFinalTarget: true) is { } target
                ? target.FullName
                : full;
        }
        catch (IOException)
        {
            return full;
        }
    }

    /// <summary>Whether an address names this machine, which inside the Sandbox is the Sandbox.</summary>
    internal static bool Localhost(string? url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase));
}
