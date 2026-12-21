using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli.Sandbox;

/// <summary>
/// The staging folder, <c>.cueline/cache/sandbox/</c>: what this machine hands the Sandbox and what
/// the Sandbox hands back.
/// <code>
/// sandbox/
///   cueline.wsb      the configuration — open it to start the same Sandbox by hand
///   bootstrap.ps1    the script that runs inside
///   cueline.json     the project's settings, with the folders as the Sandbox sees them
///   installers/      copies of the installers "sandbox.installers" names
///   fonts/           copies of this machine's files of the fonts "requires.fonts" names
///   started          written by the script as it starts: the Sandbox is up
///   sandbox.log      everything the script and the story printed, line by line
///   result.json      written last, by renaming a finished file: how it went
///   stories/         a queue only: &lt;slug&gt;.started as each story starts, &lt;slug&gt;.json when it ends
///   stop             a queue only: written by this machine to ask for no further film
///   between-stories.ps1  a queue only: "sandbox.betweenStories", run between two films
/// </code>
/// <para>
/// Inside the cache, because everything in it can be made again; shared with the Sandbox on its own,
/// with write access, beside the story's working folder and nothing else of the cache; emptied before
/// every run, so a signal from an earlier run is never read as this one's.
/// </para>
/// </summary>
internal static class SandboxStaging
{
    /// <summary>The staging folder's name inside the cache.</summary>
    public const string FolderName = "sandbox";

    /// <summary>The configuration file.</summary>
    public const string Wsb = "cueline.wsb";

    /// <summary>The bootstrap script.</summary>
    public const string Bootstrap = "bootstrap.ps1";

    /// <summary>The Sandbox's copy of the settings.</summary>
    public const string Config = ProjectConfig.FileName;

    /// <summary>The folder of installer copies.</summary>
    public const string Installers = "installers";

    /// <summary>The folder of font copies, installed inside before anything runs.</summary>
    public const string Fonts = "fonts";

    /// <summary>The file that says the script has started.</summary>
    public const string Started = "started";

    /// <summary>The script's log.</summary>
    public const string Log = "sandbox.log";

    /// <summary>The file that says how it went.</summary>
    public const string Result = "result.json";

    /// <summary>
    /// In a queue, the folder of each story's own signals: <c>&lt;slug&gt;.started</c> as it starts and
    /// <c>&lt;slug&gt;.json</c>, written whole by renaming, when it has ended.
    /// </summary>
    public const string Stories = "stories";

    /// <summary>In a queue, the file this machine writes to ask the Sandbox to play no further film.</summary>
    public const string Stop = "stop";

    /// <summary>In a queue, the copy of <c>"sandbox.betweenStories"</c>, run between two films.</summary>
    public const string Between = "between-stories.ps1";

    private static readonly JsonSerializerOptions Reading = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>The staging folder of a project whose cache is <paramref name="cache"/>.</summary>
    public static string For(string cache) => Path.Combine(cache, FolderName);

    /// <summary>
    /// Empties the staging folder and writes what the Sandbox needs into it: the configuration, the
    /// script, the settings and the installers.
    /// </summary>
    /// <returns>The path of the <c>.wsb</c> file.</returns>
    public static string Prepare(string staging, SandboxRequest request, WsbConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(configuration);

        if (Directory.Exists(staging))
            Directory.Delete(staging, recursive: true);

        Directory.CreateDirectory(staging);

        // With a byte-order mark: Windows PowerShell 5.1 reads a script without one in the machine's
        // own code page, and a path with a letter outside it would break.
        var bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

        File.WriteAllText(Path.Combine(staging, Bootstrap), SandboxBootstrap.Script(request), bom);
        File.WriteAllText(Path.Combine(staging, Config), SandboxPlan.Config(request.ConfigText), new UTF8Encoding(false));
        // The file on disk always starts the bootstrap at sign-in, so that opening it by hand starts
        // the same run — even when wsb is given the configuration without the logon command.
        var onDisk = configuration.LogonCommand is null
            ? configuration with { LogonCommand = SandboxBootstrap.Command(closeWhenDone: true) }
            : configuration;

        File.WriteAllText(Path.Combine(staging, Wsb), onDisk.ToXml(), new UTF8Encoding(false));

        if (request.Installers.Count > 0)
        {
            var folder = Directory.CreateDirectory(Path.Combine(staging, Installers)).FullName;

            for (var i = 0; i < request.Installers.Count; i++)
                File.Copy(request.Installers[i].HostPath, Path.Combine(folder, request.Installers[i].StagedName(i)));
        }

        if (request.Fonts is { Count: > 0 } fonts)
        {
            var folder = Directory.CreateDirectory(Path.Combine(staging, Fonts)).FullName;

            foreach (var font in fonts)
                File.Copy(font.HostPath, Path.Combine(folder, font.StagedName), overwrite: true);
        }

        if (request.IsQueue)
        {
            Directory.CreateDirectory(Path.Combine(staging, Stories));

            if (request.BetweenStories is { } between)
                File.Copy(between, Path.Combine(staging, Between));
        }

        return Path.Combine(staging, Wsb);
    }

    /// <summary>In a queue, whether the Sandbox has started playing <paramref name="slug"/>.</summary>
    public static bool StoryStarted(string staging, string slug)
        => File.Exists(Path.Combine(staging, Stories, slug + ".started"));

    /// <summary>In a queue, how <paramref name="slug"/> ended, or <c>null</c> while it has not.</summary>
    /// <exception cref="RenderException">The file is there but says nothing that can be read.</exception>
    public static SandboxStoryResult? TryReadStory(string staging, string slug)
    {
        var path = Path.Combine(staging, Stories, slug + ".json");

        if (!File.Exists(path))
            return null;

        string text;

        try
        {
            text = File.ReadAllText(path);
        }
        catch (IOException)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<SandboxStoryResult>(text.TrimStart('﻿'), Reading)
                ?? throw new RenderException($"The Sandbox wrote an empty result for '{slug}'.");
        }
        catch (JsonException ex)
        {
            throw new RenderException($"The Sandbox wrote a result for '{slug}' that cannot be read: {ex.Message}");
        }
    }

    /// <summary>In a queue, asks the Sandbox to play no further film: the one playing ends as it would.</summary>
    public static void RequestStop(string staging) => File.WriteAllText(Path.Combine(staging, Stop), string.Empty);

    /// <summary>Whether the script has started.</summary>
    public static bool HasStarted(string staging) => File.Exists(Path.Combine(staging, Started));

    /// <summary>
    /// How it went, or <c>null</c> while the script is still running.
    /// </summary>
    /// <exception cref="RenderException">The file is there but says nothing that can be read.</exception>
    public static SandboxResult? TryReadResult(string staging)
    {
        var path = Path.Combine(staging, Result);

        if (!File.Exists(path))
            return null;

        string text;

        try
        {
            text = File.ReadAllText(path);
        }
        catch (IOException)
        {
            // Being written or moved this very moment: read on the next look.
            return null;
        }

        return ParseResult(text);
    }

    /// <summary>Reads <c>result.json</c> as Windows PowerShell writes it — a byte-order mark included.</summary>
    /// <exception cref="RenderException">The text is not a result.</exception>
    public static SandboxResult ParseResult(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        try
        {
            return JsonSerializer.Deserialize<SandboxResult>(text.TrimStart('﻿'), Reading)
                ?? throw new RenderException("The Sandbox wrote an empty result.json.");
        }
        catch (JsonException ex)
        {
            throw new RenderException($"The Sandbox wrote a result.json that cannot be read: {ex.Message}");
        }
    }
}
