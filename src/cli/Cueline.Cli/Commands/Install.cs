using Cueline.Artifacts;
using Cueline.Cli.Installers;
using Cueline.Render;

namespace Cueline.Cli.Commands;

/// <summary>
/// Puts on this machine what Cueline needs and does not ship: ffmpeg, the browser Playwright drives,
/// and Piper with its voices.
/// <para>
/// Each says what the thing is for and where it ends up before anything is run, because "a script
/// downloads something somewhere" is not a step anybody should take on trust.
/// </para>
/// </summary>
internal static class Install
{
    /// <summary>What can be installed, and what each is, for the usage text and for the error.</summary>
    public const string Known =
        "ffmpeg (cuts the film), browsers (the Chromium Playwright drives) or piper (the free voice, with its voices)";

    /// <inheritdoc cref="Install"/>
    public static Task<int> RunAsync(string what, bool dryRun)
        => RunAsync(what, dryRun, new RealMachine(), Directory.GetCurrentDirectory(), Console.Out);

    /// <summary>Installs <paramref name="what"/>, with the options that follow it on the command line.</summary>
    public static Task<int> RunAsync(string what, string[] options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return RunAsync(what, options.Contains("--dry-run"), new RealMachine(), Directory.GetCurrentDirectory(), Console.Out, options);
    }

    /// <summary>Installs <paramref name="what"/> for the project found by walking up from <paramref name="from"/>.</summary>
    public static Task<int> RunAsync(
        string what, bool dryRun, IMachine machine, string from, TextWriter output, string[]? options = null, HttpClient? http = null)
    {
        ArgumentNullException.ThrowIfNull(what);

        return what.Trim().ToLowerInvariant() switch
        {
            "ffmpeg" => Ffmpeg.InstallAsync(machine, output, dryRun),
            "browsers" or "browser" or "chromium" => Browsers.InstallAsync(
                machine, ProjectRoot.Find(from) ?? Path.GetFullPath(from), output, dryRun),
            "piper" => PiperAsync(machine, from, output, dryRun, options ?? [], http),
            _ => throw new CuelineException($"cueline install does not know '{what}'. It installs {Known}."),
        };
    }

    /// <summary>
    /// <c>cueline install piper [--voice &lt;name&gt;] [--list [language]] [--dry-run]</c>: the program and
    /// the voices the project reads — or the one named — or, with <c>--list</c>, which voices there are.
    /// </summary>
    private static Task<int> PiperAsync(IMachine machine, string from, TextWriter output, bool dryRun, string[] options, HttpClient? http)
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

            return Piper.ListAsync(machine, languages, output, http);
        }

        var at = Array.IndexOf(options, "--voice");
        var voices = at < 0 ? Piper.VoicesFor(project)
            : at + 1 < options.Length && !options[at + 1].StartsWith('-') ? [options[at + 1]]
            : throw new CuelineException("--voice needs a voice's name, e.g. --voice pl_PL-gosia-medium. See them with: cueline install piper --list pl");

        return Piper.InstallAsync(machine, voices, output, dryRun, http);
    }
}
