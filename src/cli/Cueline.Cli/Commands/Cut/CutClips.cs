using Cueline.Artifacts;
using Cueline.Playwright;
using Cueline.Render;

namespace Cueline.Cli.Commands;

/// <summary>
/// The clips a cut plays: the videos and HTML pages <c>Step.Clip</c> names, found, filmed when they are
/// pages, measured — the same in every language, or one per language when named with <c>{lang}</c> —
/// and the agendas' lengths.
/// </summary>
internal static class CutClips
{
    /// <summary>
    /// The clip steps that asked to be heard (<c>Step.Clip(…, sound: true)</c>). A video that turns out
    /// to carry no sound is refused rather than played silent: the story asked to hear it, and a film
    /// that quietly drops what was asked for is found out only by somebody watching it.
    /// </summary>
    internal static async Task<HashSet<int>> ClipSoundsAsync(StepsDocument steps, IReadOnlyDictionary<int, string> clipFiles)
    {
        var heard = new HashSet<int>();
        var probe = new FilmProbe();

        foreach (var step in steps.Steps.Where(s => s.Kind == "clip" && s.ClipSound == true && s.N is not null))
        {
            var n = step.N!.Value;

            if (!clipFiles.TryGetValue(n, out var file))
                continue;

            if (!await probe.HasAudioAsync(file))
                throw new RenderException(
                    $"Step {n} of '{steps.Slug}' plays '{step.Clip}' with its sound, and '{file}' has no sound. " +
                    "Play a video that carries its own sound, or leave sound out of Step.Clip.");

            heard.Add(n);
        }

        return heard;
    }

    /// <summary>
    /// Where each clip step's video is, and how long it lasts — with every HTML page filmed into
    /// a video first. A clip named with <c>{lang}</c> is a different file in every language and is
    /// left for <see cref="LanguageClipsAsync"/>.
    /// </summary>
    internal static async Task<(Dictionary<int, string> Files, Dictionary<int, int> Lengths)> ClipsAsync(
        StepsDocument steps,
        ProjectConfig config,
        string folder,
        ProjectPaths paths,
        CancellationToken cancellationToken = default)
    {
        var files = new Dictionary<int, string>();
        var lengths = new Dictionary<int, int>();
        var probe = new FilmProbe();

        // An agenda has no file yet, but its length is known now.
        foreach (var step in steps.Steps.Where(s => s.Kind == "clip" && s.N is not null && s.Agenda == true))
            lengths[step.N!.Value] = AgendaMs(step, steps.Slug, config);

        foreach (var step in steps.Steps.Where(s => s.Kind == "clip" && s.N is not null && s.Clip is not null && !s.Clip.Contains(LanguagePlaceholder, StringComparison.Ordinal)))
            (files[step.N!.Value], lengths[step.N.Value]) = await ClipAsync(step, steps.Slug, config, folder, paths, probe, cancellationToken);

        return (files, lengths);
    }

    /// <summary>
    /// How long an agenda stays up: what its step asked for, or the project's. It has no file yet — it
    /// is drawn once the plan exists — and the plan stretches it to its narration.
    /// </summary>
    private static int AgendaMs(StepEntry step, string slug, ProjectConfig config)
    {
        // "agenda": null — in a variant, a line or a story's setting — leaves the agenda step with no
        // slate to draw. Said plainly instead of a NullReferenceException halfway through a render.
        if (config.Look.Agenda is null)
            throw new RenderException(
                $"Step {step.N} of '{slug}' is Step.Agenda(), and \"look.agenda\" is switched off (null) for this " +
                "film — in a variant, a line or the story's [CuelineSetting]. An agenda step needs its slate: leave " +
                "\"look.agenda\" in place there, or take Step.Agenda() out of the story.");

        var seconds = step.ClipSeconds ?? config.Look.Agenda.Seconds;

        // The step's own length was checked when the story was read; only the project's can be wrong here.
        if (seconds <= 0 || double.IsNaN(seconds))
            throw new RenderException(
                $"\"look.agenda.seconds\" is {seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)} " +
                $"in cueline.json, and step {step.N} of '{slug}' takes its length from there; an agenda has to stay up some time.");

        return (int)Math.Round(seconds * 1000);
    }

    /// <summary>A clip step's video, and how long it plays: an HTML page filmed into a video first, a video measured.</summary>
    private static async Task<(string File, int Ms)> ClipAsync(
        StepEntry step, string slug, ProjectConfig config, string folder, ProjectPaths paths, FilmProbe probe, CancellationToken cancellationToken)
    {
        var n = step.N!.Value;
        var named = paths.Asset(step.Clip!);

        if (!File.Exists(named))
            throw new RenderException(
                $"Step {n} of '{slug}' plays '{step.Clip}', which is '{named}' — and it is not there. " +
                "A bare name is looked for in the project's assets folder (.cueline/assets unless " +
                "\"paths.assets\" says otherwise).");

        var asked = step.ClipSeconds is { } seconds ? (int)Math.Round(seconds * 1000) : (int?)null;

        if (Path.GetExtension(named).Equals(".html", StringComparison.OrdinalIgnoreCase)
            || Path.GetExtension(named).Equals(".htm", StringComparison.OrdinalIgnoreCase))
        {
            var ms = asked ?? FilmPlan.DefaultClipMs;
            var video = Path.Combine(folder, ClipFolder, StepFiles.Named(n, ".mp4"));

            Console.WriteLine($"clip  step {n,-3} filming {Path.GetFileName(named)} ({ms / 1000.0:0.#} s)");

            await Photographer.FilmAsync(
                Photographer.UrlFor(named),
                video,
                config.Capture.Width,
                config.Capture.Height,
                ms,
                config.Encoding.Fps,
                paths.Temporary);

            return (video, ms);
        }

        var length = await probe.MeasureAsync(named, cancellationToken);

        return (named, asked is { } limit ? Math.Min(limit, length) : length);
    }

    /// <summary>What a clip named with <c>{lang}</c> becomes in one language: <c>promo-{lang}.mp4</c> → <c>promo-pl.mp4</c>.</summary>
    internal const string LanguagePlaceholder = "{lang}";

    /// <summary>
    /// The clips of one language: those named with <c>{lang}</c> found and measured for it — a film in
    /// every language plays its own version of another film — laid over the ones that are the same in
    /// every language. A story without such a clip gets the same two dictionaries back.
    /// </summary>
    internal static async Task<(IReadOnlyDictionary<int, string> Files, IReadOnlyDictionary<int, int> Lengths)> LanguageClipsAsync(
        StepsDocument steps,
        ProjectPaths paths,
        string language,
        IReadOnlyDictionary<int, string> files,
        IReadOnlyDictionary<int, int> lengths,
        ProjectConfig? config = null,
        string? folder = null,
        CancellationToken cancellationToken = default)
    {
        var named = steps.Steps
            .Where(s => s.Kind == "clip" && s.N is not null && s.Clip?.Contains(LanguagePlaceholder, StringComparison.Ordinal) == true)
            .ToList();

        if (named.Count == 0)
            return (files, lengths);

        var ownFiles = new Dictionary<int, string>(files);
        var ownLengths = new Dictionary<int, int>(lengths);
        var probe = new FilmProbe();

        foreach (var step in named)
        {
            var n = step.N!.Value;
            var file = paths.Asset(step.Clip!.Replace(LanguagePlaceholder, language, StringComparison.Ordinal));

            if (!File.Exists(file))
                throw new RenderException(
                    $"Step {n} of '{steps.Slug}' plays '{step.Clip}', which in {language} is '{file}' — and it is not there.");

            var asked = step.ClipSeconds is { } seconds ? (int)Math.Round(seconds * 1000) : (int?)null;

            if (Path.GetExtension(file).Equals(".html", StringComparison.OrdinalIgnoreCase) || Path.GetExtension(file).Equals(".htm", StringComparison.OrdinalIgnoreCase))
            {
                // A page per language — a board of a film made from a document says its text in the
                // language being cut — is filmed for that language, as a page the same in every one is.
                if (config is null || folder is null)
                    throw new RenderException(
                        $"Step {n} of '{steps.Slug}' plays the page '{step.Clip}' per language, and there is nothing here to film it with.");

                var ms = asked ?? FilmPlan.DefaultClipMs;
                var video = Path.Combine(folder, ClipFolder, language, StepFiles.Named(n, ".mp4"));

                Console.WriteLine($"clip  step {n,-3} filming {Path.GetFileName(file)} ({ms / 1000.0:0.#} s)");
                Directory.CreateDirectory(Path.GetDirectoryName(video)!);

                await Photographer.FilmAsync(
                    Photographer.UrlFor(file), video, config.Capture.Width, config.Capture.Height, ms, config.Encoding.Fps, paths.Temporary);

                ownFiles[n] = video;
                ownLengths[n] = ms;
                continue;
            }
            var length = await probe.MeasureAsync(file, cancellationToken);

            ownFiles[n] = file;
            ownLengths[n] = asked is { } limit ? Math.Min(limit, length) : length;
        }

        return (ownFiles, ownLengths);
    }

    /// <summary>Where filmed HTML clips go, inside a story's own folder.</summary>
    private const string ClipFolder = "clips";
}
