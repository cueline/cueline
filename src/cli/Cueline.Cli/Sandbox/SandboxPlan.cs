using System.Text.Json;
using System.Text.Json.Nodes;

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli.Sandbox;

/// <summary>
/// Plans one recording inside Windows Sandbox: which folders are shared and how, what the project
/// looks like from inside, and what the bootstrap script does.
/// <para>
/// The rules, each for a reason:
/// </para>
/// <list type="bullet">
/// <item>The test project's build output is shared <b>read-only</b>: nothing in the Sandbox may change
/// what the person built. The bootstrap copies it into a folder of the Sandbox's own, because tests
/// write beside themselves (<c>TestResults</c>, logs), and that copy is thrown away with the Sandbox.</item>
/// <item>Two folders are shared <b>with write access</b>, and both are the cache's: the story's own working
/// folder, where the recording and its timeline land and the cut on this machine reads them, exactly as
/// without isolation; and the staging folder, through which the Sandbox answers. The rest of the cache —
/// other stories, every spoken clip — is not shared.</item>
/// <item>The films folder is <b>not</b> shared: the recording writes no film, and the films are cut here.</item>
/// <item>.NET, ffmpeg and the browser are lent read-only from this machine, not downloaded: the same
/// versions the story already works with, and nothing fetched from the internet at all.</item>
/// <item>The project's own folders (<c>"sandbox.folders"</c>) are mapped, never copied — a folder of
/// test data costs nothing however big it is — read-only unless the project says <c>"write": true</c>,
/// and at the same path as on this machine unless it names another.</item>
/// </list>
/// </summary>
internal static class SandboxPlan
{
    /// <summary>The folders to share, in the order they are mapped.</summary>
    public static IReadOnlyList<MappedFolder> Folders(SandboxRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // A queue shares each of its stories' working folders, one by one: never the work folder as a
        // whole, which holds every other story's too.
        var folders = new List<MappedFolder>
        {
            new(Path.GetDirectoryName(Path.GetFullPath(request.AssemblyPath))!, SandboxFolders.TestsIn, ReadOnly: true),
        };

        folders.AddRange(request.Slugs.Distinct(StringComparer.Ordinal)
            .Select(slug => new MappedFolder(request.Paths.WorkFor(slug), SandboxFolders.In(SandboxFolders.Work, slug), ReadOnly: false)));

        folders.Add(new(SandboxStaging.For(request.Paths.Cache), SandboxFolders.Staging, ReadOnly: false));

        if (Directory.Exists(request.Paths.Assets))
            folders.Add(new(request.Paths.Assets, SandboxFolders.AssetsIn, ReadOnly: true));

        if (Directory.Exists(request.Paths.Scripts))
            folders.Add(new(request.Paths.Scripts, SandboxFolders.ScriptsIn, ReadOnly: true));

        if (request.Tools.Dotnet is { } dotnet)
            folders.Add(new(dotnet, SandboxFolders.Dotnet, ReadOnly: true));

        if (request.Tools.Ffmpeg is { } ffmpeg)
            folders.Add(new(ffmpeg, SandboxFolders.Ffmpeg, ReadOnly: true));

        if (request.Tools.Browsers is { } browsers)
            folders.Add(new(browsers, SandboxFolders.Browsers, ReadOnly: true));

        folders.AddRange(request.Shared ?? []);

        return folders;
    }

    /// <summary>The Sandbox's configuration: the folders, the settings, and the logon command when there is no <c>wsb</c>.</summary>
    public static WsbConfiguration Configuration(SandboxRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new WsbConfiguration(
            Folders(request),
            request.ViaLogon ? SandboxBootstrap.Command(closeWhenDone: true) : null,
            request.Settings.Networking,
            request.Settings.VGpu,
            request.Settings.MemoryInMB);
    }

    /// <summary>
    /// The project's <c>cueline.json</c> as the story inside the Sandbox reads it: every setting exactly
    /// as written, except the folders, which point at where they are inside the Sandbox.
    /// <para>
    /// <c>cacheDirectory</c> is left out: spoken clips kept somewhere shared are not shared with the
    /// Sandbox, and a recording does not read them — it reads how long each sentence lasts from the
    /// story's working folder.
    /// </para>
    /// </summary>
    public static string Config(string? configText)
    {
        var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        var root = string.IsNullOrWhiteSpace(configText)
            ? []
            : JsonNode.Parse(configText, documentOptions: options) as JsonObject
                ?? throw new ProjectConfigException("cueline.json does not hold an object, so it cannot be read inside the Sandbox.");

        // The file is read without regard to case, so "Paths" is the same key as "paths".
        foreach (var name in root.Select(p => p.Key).Where(IsReplaced).ToList())
            root.Remove(name);

        root["paths"] = new JsonObject
        {
            ["cache"] = SandboxFolders.Cache,
            ["films"] = SandboxFolders.Films,
            ["assets"] = SandboxFolders.AssetsIn,
            ["scripts"] = SandboxFolders.ScriptsIn,
        };

        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });

        static bool IsReplaced(string key)
            => key.Equals("paths", StringComparison.OrdinalIgnoreCase)
                || key.Equals("cacheDirectory", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// One way of playing the story, rewritten for the Sandbox: the assembly is the copy inside it,
    /// and the process starts where the same process would start here — the build output or the project.
    /// </summary>
    public static TestCommand Translate(TestCommand command, string assemblyPath, string projectRoot)
    {
        ArgumentNullException.ThrowIfNull(command);

        var full = Path.GetFullPath(assemblyPath);
        var output = Path.GetDirectoryName(full)!;
        var inside = SandboxFolders.In(SandboxFolders.Tests, Path.GetFileName(full));

        var arguments = command.Arguments
            .Select(a => a == assemblyPath || a == full ? inside : a)
            .ToList();

        var directory = ProjectPaths.SamePlace(command.WorkingDirectory, output) ? SandboxFolders.Tests
            : ProjectPaths.SamePlace(command.WorkingDirectory, projectRoot) ? SandboxFolders.Project
            : throw new InvalidOperationException($"A test command starts in '{command.WorkingDirectory}', which has no place in the Sandbox.");

        return command with { Arguments = arguments, WorkingDirectory = directory };
    }

    /// <summary>The folders a mapping may sit below but never be: they hold what Windows' own programs need.</summary>
    private static readonly string[] SandboxProfiles =
        [@"C:\Users\WDAGUtilityAccount", @"C:\Users\Public", @"C:\Users\Default", @"C:\Users\Default User", @"C:\Users\All Users"];

    private static readonly string[] ProtectedRoots = [@"C:\Program Files", @"C:\Program Files (x86)", @"C:\ProgramData"];

    /// <summary>
    /// The folders <c>"sandbox.folders"</c> shares, each checked on this machine before anything is
    /// paid for: the folder is there, the place inside is an absolute path on the Sandbox's only drive
    /// (<c>C:</c>), it is neither Cueline's own (<c>C:\Cueline</c>, or a folder holding it), Windows'
    /// (<c>C:\Windows</c>), <c>C:\Users</c> itself or the Sandbox's own profiles below it, nor one of <c>C:\Program Files</c>,
    /// <c>C:\Program Files (x86)</c> and <c>C:\ProgramData</c> itself (a folder below them is fine), and
    /// no two share one place or sit one inside the other.
    /// </summary>
    /// <exception cref="RenderException">An entry breaks one of those rules; the message names it.</exception>
    public static IReadOnlyList<MappedFolder> SharedFolders(ProjectPaths paths, IReadOnlyList<SandboxFolderEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(entries);

        var folders = new List<MappedFolder>();

        foreach (var entry in entries)
        {
            var host = Host(paths, entry);
            var inside = Inside(entry, host);

            RefuseReserved(entry, inside);
            RefuseClash(folders, host, inside);

            folders.Add(new MappedFolder(host, inside, ReadOnly: !entry.Write));
        }

        return folders;
    }

    /// <summary>The folder on this machine an entry shares, which has to be there.</summary>
    private static string Host(ProjectPaths paths, SandboxFolderEntry entry)
    {
        if (entry is null || string.IsNullOrWhiteSpace(entry.Host))
            throw new RenderException("\"sandbox.folders\" has an entry without a \"host\".");

        var host = Path.TrimEndingDirectorySeparator(paths.Resolve(entry.Host));

        if (!Directory.Exists(host))
            throw new RenderException(
                $"\"sandbox.folders\" names '{entry.Host}', which is not a folder on this machine: {host}. " +
                "Windows Sandbox does not start with a shared folder missing.");

        return host;
    }

    /// <summary>Where an entry's folder appears inside the Sandbox: an absolute path on its C: drive.</summary>
    private static string Inside(SandboxFolderEntry entry, string host)
    {
        var asked = Asked(host, entry.Sandbox);
        var inside = WindowsPath(asked)
            ?? throw new RenderException(
                $"\"sandbox.folders\": '{asked}' (for '{entry.Host}') is not an absolute Windows path, so it has no place " +
                @"inside the Sandbox. Write it as C:\Folder\Below.");

        if (!inside.StartsWith(@"C:\", StringComparison.Ordinal))
            throw new RenderException(
                $"\"sandbox.folders\": '{entry.Host}' would appear at {inside}, but the Sandbox has only a C: drive. " +
                "Set its \"sandbox\" to a folder on C:.");

        return inside;
    }

    /// <summary>Refuses a place inside the Sandbox that is Cueline's own, Windows', or its users'.</summary>
    private static void RefuseReserved(SandboxFolderEntry entry, string inside)
    {
        if (Within(inside, SandboxFolders.Root) || Within(SandboxFolders.Root, inside))
            throw new RenderException(
                $"\"sandbox.folders\": '{entry.Host}' would appear at {inside}, which clashes with Cueline's own place " +
                $"in the Sandbox ({SandboxFolders.Root}). Choose another \"sandbox\".");

        if (Within(inside, @"C:\Windows"))
            throw new RenderException(
                $"\"sandbox.folders\": '{entry.Host}' would appear at {inside}, inside Windows itself. Choose another \"sandbox\".");

        // The Sandbox's own user, and the profiles Windows builds users from, live below C:\Users: a
        // folder mapped there could cover its desktop or its profile. Another user's name is free — a
        // repository under C:\Users\<you>\... keeps its own path inside, so absolute paths still work.
        if (string.Equals(inside, @"C:\Users", StringComparison.OrdinalIgnoreCase)
            || SandboxProfiles.Any(profile => Within(inside, profile)))
            throw new RenderException(
                $"\"sandbox.folders\": '{entry.Host}' would appear at {inside}, inside the Sandbox's user folders. Choose another \"sandbox\".");

        // A folder below them is fine (C:\Program Files\Vendor\Filters); the roots themselves hold Windows' own programs.
        if (ProtectedRoots.FirstOrDefault(root => string.Equals(inside, root, StringComparison.OrdinalIgnoreCase)) is { } covered)
            throw new RenderException(
                $"\"sandbox.folders\": '{entry.Host}' would cover {covered} itself, and what Windows keeps there with it. " +
                "Map a folder below it instead.");
    }

    /// <summary>Refuses a place another shared folder takes, or one inside or round another's.</summary>
    private static void RefuseClash(List<MappedFolder> folders, string host, string inside)
    {
        if (folders.Find(f => string.Equals(f.SandboxFolder, inside, StringComparison.OrdinalIgnoreCase)) is { } twice)
            throw new RenderException(
                $"\"sandbox.folders\": '{twice.HostFolder}' and '{host}' would both appear at {inside}. " +
                "Give one of them another \"sandbox\".");

        if (folders.Find(f => Within(inside, f.SandboxFolder) || Within(f.SandboxFolder, inside)) is { } nested)
            throw new RenderException(
                $"\"sandbox.folders\": '{nested.HostFolder}' at {nested.SandboxFolder} and '{host}' at {inside} would be one inside the other. " +
                "Map them to places side by side.");
    }

    /// <summary>
    /// Where a shared folder is asked to appear inside the Sandbox: where <c>"sandbox"</c> says, or —
    /// left out, <c>null</c> or blank — the same path as on this machine.
    /// </summary>
    public static string Asked(string host, string? sandbox)
        => string.IsNullOrWhiteSpace(sandbox) ? host : sandbox;

    /// <summary>
    /// An absolute Windows path, written the one way it is compared — drive letter in capitals,
    /// backslashes, no trailing one — or <c>null</c> when <paramref name="path"/> is none: relative,
    /// with <c>.</c> or <c>..</c> in it, or with a character no Windows path may have.
    /// <para>Read by hand, not with <see cref="Path"/>: it is a path on a Windows that is not this machine.</para>
    /// </summary>
    public static string? WindowsPath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var p = path.Trim().Replace('/', '\\');

        if (p.Length < 3 || !char.IsAsciiLetter(p[0]) || p[1] != ':' || p[2] != '\\')
            return null;

        var parts = p[3..].Split('\\', StringSplitOptions.RemoveEmptyEntries);

        if (parts.Any(part => part is "." or ".." || part.IndexOfAny(['<', '>', ':', '"', '|', '?', '*']) >= 0 || part.EndsWith(' ') || part.EndsWith('.')))
            return null;

        return char.ToUpperInvariant(p[0]) + @":\" + string.Join('\\', parts);
    }

    /// <summary>Whether <paramref name="path"/> is <paramref name="folder"/> or inside it; both as <see cref="WindowsPath"/> writes them.</summary>
    private static bool Within(string path, string folder)
        => string.Equals(path, folder, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(folder.TrimEnd('\\') + @"\", StringComparison.OrdinalIgnoreCase);
}
