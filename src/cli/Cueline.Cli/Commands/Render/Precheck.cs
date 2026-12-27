using Cueline.Cli.Installers;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Cli.Commands;

/// <summary>
/// The checks of <c>cueline doctor</c> that <c>cueline render</c> makes itself, before a word is said
/// or a frame recorded — and refuses to start when one fails.
/// <para>
/// Only what would spoil the film stops it: ffmpeg and ffprobe (no cut without them), the Chromium the
/// story's Playwright drives (no recording without it), libass when vertical or square versions are
/// asked for, the fonts of <c>"requires.fonts"</c> (the project's word that a film in a fallback face is
/// wrong), a display scaled to anything but 100 % under a desktop story recorded on this desktop — only
/// when the project asks for that with <c>"desktop.requireScale100"</c>; otherwise it is a warning — and
/// a mistake in the lines or variants of <c>cueline.json</c>. Each one is something the
/// run would trip on later anyway — after paying for speech, or after minutes of recording.
/// </para>
/// <para>
/// A missing speech key or engine is only said, never a reason to stop: a film whose every sentence
/// is cached renders on a machine with neither, and the narration — which comes before the recording —
/// stops the run by itself when a sentence does need them. The rest of doctor (desktop, OCR, Sandbox
/// readiness, unknown keys) is left to doctor; the Sandbox has its own check when it is used.
/// </para>
/// </summary>
internal static class Precheck
{
    /// <summary>What the run is going to do, as far as the checks go.</summary>
    /// <param name="FramesOnly">Stills and the guide only: no narration, no ffmpeg.</param>
    /// <param name="Silent">No narration.</param>
    /// <param name="Language">One language instead of every one.</param>
    /// <param name="Socials">Vertical or square versions are asked for, so libass is needed.</param>
    internal sealed record Run(bool FramesOnly, bool Silent, Language? Language, bool Socials)
    {
        /// <summary>Whether it records in Windows Sandbox, whose desktop is its own: this display's scale does not matter then.</summary>
        public bool Isolated { get; init; }
    }

    /// <summary>
    /// Checks the machine for <paramref name="run"/> and throws, listing everything missing at once,
    /// when anything that would stop the film is. Warnings go to <paramref name="output"/>.
    /// </summary>
    /// <exception cref="RenderException">Something the film needs is missing; nothing has been said or recorded.</exception>
    internal static async Task EnsureAsync(Workspace workspace, IMachine machine, Run run, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(run);

        var blockers = await BlockersAsync(workspace, machine, run);

        if (!run.FramesOnly && !run.Silent)
        {
            foreach (var warning in SpeechWarnings(workspace, run.Language))
                output.WriteLine(warning);
        }

        if (ScaleWarning(workspace, machine, run) is { } scale)
            output.WriteLine(scale);

        // Where a missing font would have stopped the render: it goes on, and says it did not look.
        if (workspace.Config.Requires.Fonts.Length > 0 && machine.FontsBlocked())
        {
            output.WriteLine($"fonts      WARNING — \"requires.fonts\" not checked. {Doctor.BlockedHint}");
        }

        if (blockers.Count == 0)
            return;

        throw new RenderException(
            "This machine cannot make the film yet, so nothing was said or recorded:\n" +
            string.Concat(blockers.Select(b => $"  - {b}\n")) +
            "'cueline doctor' says the same, with everything else it checks.");
    }

    /// <summary>Everything that would stop <paramref name="run"/>, each with its fix; empty when nothing would.</summary>
    internal static async Task<IReadOnlyList<string>> BlockersAsync(Workspace workspace, IMachine machine, Run run)
    {
        var blockers = new List<string>();

        blockers.AddRange(Doctor.ConfigProblems(workspace.Root).Select(p => $"{p} — {Doctor.FixConfig}"));

        if (!run.FramesOnly)
        {
            var ffmpeg = await machine.StartsAsync(FfmpegCommands.Ffmpeg);

            foreach (var (program, ready) in new[] { (FfmpegCommands.Ffprobe, await machine.StartsAsync(FfmpegCommands.Ffprobe)), (FfmpegCommands.Ffmpeg, ffmpeg) })
            {
                if (ready)
                    continue;

                blockers.Add(Ffmpeg.Locate(machine, program) is { } landed
                    ? $"{program} is installed at {landed}, but not on this terminal's PATH — open a new terminal and render again"
                    : $"{program} is missing — run: {Doctor.InstallFfmpeg}");
            }

            if (run.Socials && ffmpeg && !await SocialCut.CanBurnSubtitlesAsync())
                blockers.Add($"{SocialCut.MissingLibass} — replace ffmpeg with a build that has libass, or leave out the vertical and square versions");
        }

        // Read from the very build being played: the browser a story needs is the one its Playwright was made for.
        // A story played through "test.command" brings its own browser; a desktop story has none.
        if (!workspace.IsContract
            && PlaywrightDriver.Read(Path.GetDirectoryName(workspace.AssemblyPath)!) is { } driver
            && !Browsers.Installed(machine, driver))
        {
            blockers.Add(
                $"Playwright {driver.Version} drives Chromium {driver.Revision}, which is not in {Browsers.Store(machine, driver)} — run: {Doctor.InstallBrowsers}");
        }

        foreach (var family in Doctor.MissingFonts(workspace.Config.Requires.Fonts, machine) ?? [])
            blockers.Add($"the font \"{family}\" (\"requires.fonts\") is not installed — {Doctor.FixFont(family)}");

        // A desktop story played on this desktop at a scale other than 100 %: a blocker only when the
        // project asks for one. A render that worked before keeps working; ScaleWarning says it instead.
        if (workspace.Config.Desktop.RequireScale100 && ScaleProblem(workspace, machine, run) is { } scale)
            blockers.Add($"{scale} (\"desktop.requireScale100\") — {Doctor.FixScale}");

        return blockers;
    }

    /// <summary>
    /// The warning a render prints, before anything is said or recorded, when a desktop story records
    /// on this desktop at a scale other than 100 % — with the fix — or <c>null</c>: at 100 %, for a
    /// browser story, in Windows Sandbox (whose desktop is its own), or when
    /// <c>"desktop.requireScale100"</c> makes it a blocker instead.
    /// </summary>
    internal static string? ScaleWarning(Workspace workspace, IMachine machine, Run run)
    {
        ArgumentNullException.ThrowIfNull(workspace);

        return !workspace.Config.Desktop.RequireScale100 && ScaleProblem(workspace, machine, run) is { } scale
            ? $"scale      WARNING — {scale}. Fix: {Doctor.FixScale}"
            : null;
    }

    /// <summary>What is wrong with the display's scale for this run, or <c>null</c>: see <see cref="Doctor.ScaleProblem"/>.</summary>
    private static string? ScaleProblem(Workspace workspace, IMachine machine, Run run)
        => !run.Isolated && Isolated.IsDesktop(workspace) ? Doctor.ScaleProblem(machine.Desktop()) : null;

    /// <summary>
    /// A line for every built-in speech service the run speaks with whose key is not there — needed
    /// only for a sentence not already cached.
    /// </summary>
    private static IEnumerable<string> SpeechWarnings(Workspace workspace, Language? language)
    {
        var render = workspace.Config.ForRendering(workspace.Root);
        var secrets = new SpeechSecrets(render.SecretsId);

        return render.Voices
            .Where(v => language is null || v.Key == language)
            .Select(v => v.Value.Engine)
            .Where(engine => CloudEngines.IsBuiltIn(engine, render))
            .Distinct(StringComparer.Ordinal)
            .Select(engine => (engine, missing: CloudEngines.MissingCredential(engine, secrets)))
            .Where(e => e.missing is not null)
            .Select(e => $"speech     WARNING — {e.engine}: {e.missing} (needed only for sentences not said before)");
    }
}
