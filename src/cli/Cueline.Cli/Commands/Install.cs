using Cueline.Artifacts;
using Cueline.Cli.Installers;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Cli.Commands;

/// <summary>
/// Puts on this machine what Cueline needs and does not ship: ffmpeg, the browser Playwright drives,
/// Piper with its voices, and Cueline Voice.
/// <para>
/// Each says what the thing is for and where it ends up before anything is run, because "a script
/// downloads something somewhere" is not a step anybody should take on trust.
/// </para>
/// </summary>
internal static class Install
{
    /// <summary>What can be installed, and what each is, for the usage text and for the error.</summary>
    public const string Known =
        "ffmpeg (cuts the film), browsers (the Chromium Playwright drives), piper (the free voice, with its voices) " +
        "or cueline-voice (voices on an NVIDIA graphics card, Windows)";

    /// <inheritdoc cref="Install"/>
    public static Task<int> RunAsync(string what, bool dryRun)
        => RunAsync(what, dryRun, new RealMachine(), Directory.GetCurrentDirectory(), Console.Out);

    /// <summary>Installs <paramref name="what"/>, with the options that follow it on the command line.</summary>
    public static Task<int> RunAsync(string what, string[] options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var agreed = options.Contains("--yes") || options.Contains("-y");

        return RunAsync(
            what, options.Contains("--dry-run"), new RealMachine(), Directory.GetCurrentDirectory(), Console.Out, options,
            asking: agreed ? null : Terminal.System);
    }

    /// <summary>
    /// Installs <paramref name="what"/> for the project found by walking up from <paramref name="from"/>,
    /// asking at <paramref name="asking"/>, when given, before a narrator is downloaded.
    /// </summary>
    public static Task<int> RunAsync(
        string what, bool dryRun, IMachine machine, string from, TextWriter output, string[]? options = null, HttpClient? http = null,
        Terminal? asking = null)
    {
        ArgumentNullException.ThrowIfNull(what);

        return what.Trim().ToLowerInvariant() switch
        {
            "ffmpeg" => Ffmpeg.InstallAsync(machine, output, dryRun),
            "browsers" or "browser" or "chromium" => Browsers.InstallAsync(
                machine, ProjectRoot.Find(from) ?? Path.GetFullPath(from), output, dryRun),
            "piper" => PiperAsync(machine, from, output, dryRun, options ?? [], http, asking),
            CloudEngines.CuelineVoice or "voice" => new CuelineVoiceInstaller(machine, output, new CuelineVoiceProcesses(), http)
                .InstallAsync(dryRun, options?.Any(o => o is "--yes" or "-y") == true, asking),
            _ => throw new CuelineException($"cueline install does not know '{what}'. It installs {Known}."),
        };
    }

    /// <summary>
    /// <c>cueline install piper [--voice &lt;name&gt;] [--list [language]] [--dry-run] [--yes]</c>: the program
    /// and the voices the project reads — or the one named — or, with <c>--list</c>, which voices there are.
    /// Nothing is downloaded before a yes, given at the question or as <c>--yes</c>.
    /// </summary>
    private static async Task<int> PiperAsync(
        IMachine machine, string from, TextWriter output, bool dryRun, string[] options, HttpClient? http, Terminal? asking)
    {
        var found = ProjectRoot.Find(from);
        var project = found is null ? null : ProjectConfig.Load(found).ForRendering(found);
        var listAt = Array.IndexOf(options, "--list");

        if (listAt >= 0)
        {
            var language = listAt + 1 < options.Length && !options[listAt + 1].StartsWith('-') ? options[listAt + 1] : null;
            IReadOnlyList<string?> languages = language is not null ? [language]
                : project is not null ? [.. project.Languages]
                : [null];

            return await Piper.ListAsync(machine, languages, output, http);
        }

        var at = Array.IndexOf(options, "--voice");
        var voices = at < 0 ? Piper.VoicesFor(project)
            : at + 1 < options.Length && !options[at + 1].StartsWith('-') ? [options[at + 1]]
            : throw new CuelineException("--voice needs a voice's name, e.g. --voice pl_PL-gosia-medium. See them with: cueline install piper --list pl");

        if (!dryRun && asking is not null && await Piper.NoticeAsync(machine, voices, http) is { } notice)
        {
            asking.Out.WriteLine(notice);

            if (!asking.Interactive)
            {
                asking.Out.WriteLine("Nothing was downloaded: there is nobody to ask. Once you agree to the above, run it again with --yes.");

                return 1;
            }

            if (!asking.Confirm("Download?", fallback: false))
            {
                asking.Out.WriteLine("Nothing was downloaded.");

                return 1;
            }
        }

        return await Piper.InstallAsync(machine, voices, output, dryRun, http);
    }
}
