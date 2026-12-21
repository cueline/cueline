using System.Globalization;

using static Cueline.Render.FfmpegValues;

namespace Cueline.Render;

internal sealed partial class Cutter
{
    /// <summary>
    /// The inputs for clips and insets: each clip's video, then each inset's picture followed by its
    /// caption when it has one. Internal so that a test can check that what is opened is what the
    /// graph refers to.
    /// </summary>
    internal IReadOnlyList<string> LayerInputs(FilmPlan plan)
    {
        var arguments = new List<string>();

        foreach (var clip in Spliced(plan))
        {
            if (clip.ClipStep is not { } step || !_options.ClipFiles.TryGetValue(step, out var file))
                throw new RenderException(
                    $"Step {clip.ClipStep} plays '{clip.Clip}', and nothing says where that file is. " +
                    "This is a bug in Cueline — the command that cuts finds every clip before it starts.");

            // Opened once, played once; what is missing at the end is held, not looped — a clip
            // looping back to its first frame under the last words of its sentence reads as a stutter.
            arguments.AddRange(["-i", Required(file, $"The clip '{clip.Clip}' of step {step}")]);
        }

        foreach (var layer in _options.Insets)
        {
            var file = Required(layer.File, $"The inset of step {layer.N}");

            // -t on a looped clip too: it is endless, and ffmpeg waits for an endless input to end.
            arguments.AddRange(layer.Video
                ? ["-stream_loop", "-1", "-t", Seconds(Shown(layer)), "-i", file]
                : Still(file, Shown(layer), _options.Fps));

            if (layer.Caption is { } caption)
                arguments.AddRange(Still(Required(caption, $"The caption of the inset of step {layer.N}"), Shown(layer), _options.Fps));
        }

        return arguments;
    }

    /// <summary>How many inputs <see cref="LayerInputs"/> opens.</summary>
    private int LayerInputCount(FilmPlan plan)
        => Spliced(plan).Count + _options.Insets.Sum(l => l.Caption is null ? 1 : 2);

    /// <summary>The full path of a file the cut opens, or a message saying it is not there.</summary>
    private static string Required(string file, Func<string, string> missing)
    {
        var path = Path.GetFullPath(file);

        return File.Exists(path) ? path : throw new RenderException(missing(path));
    }

    /// <inheritdoc cref="Required(string, Func{string, string})"/>
    private static string Required(string file, string what)
        => Required(file, path =>
            $"{what} is '{path}', which is not there. A bare name is looked for in the project's assets folder " +
            "(.cueline/assets unless \"paths.assets\" says otherwise).");

    /// <summary>
    /// Everything said about how the film is written out. Internal so that it can be read in
    /// a test: whether a setting reached ffmpeg is not something a finished file can be asked.
    /// </summary>
    internal IReadOnlyList<string> Encoding(int durationMs, string outputPath)
    {
        var arguments = new List<string> { "-c:v", _options.VideoCodec };

        // Said only when there is something to say. A hardware encoder has neither of these — hand
        // h264_nvenc a -crf and it refuses the whole command — so a project pointed at one leaves
        // them out and says what it needs in ExtraArgs instead.
        if (!string.IsNullOrWhiteSpace(_options.Preset))
            arguments.AddRange(["-preset", _options.Preset]);

        if (_options.Crf is { } crf)
            arguments.AddRange(["-crf", crf.ToString(CultureInfo.InvariantCulture)]);

        // Tuned against what dark boards suffer: adaptive quantisation that favours dark, flat areas
        // (x264's default starves them), a stronger one, a lighter deblocking filter that leaves the
        // browser's dither in a gradient alone instead of smoothing it into bands, and psychovisual
        // trellis that keeps that fine grain. Measured on a gradient-heavy board against the lossless
        // recording: SSIM 0.9984 at crf 18 with aq-mode=3 alone, 0.9994 with this at crf 10, and the
        // bands and smears gone. Only for libx264, which is the only encoder that knows the option,
        // and only when the project has not tuned x264 itself.
        if (TunesAdaptiveQuantisation)
            arguments.AddRange(["-x264-params", X264Tuning]);

        arguments.AddRange(
        [
            // Forced without exception. Without it Safari and a good deal of hardware show a black
            // rectangle, and it is the kind of thing only ever discovered by someone else.
            "-pix_fmt", "yuv420p",

            // Lets a player start before the whole file has arrived.
            "-movflags", "+faststart",

            "-t", Seconds(durationMs),
        ]);

        // Last, so that where ffmpeg takes the final word these get it. The escape hatch for
        // everything no fixed set of settings can cover.
        arguments.AddRange(_options.ExtraArgs);

        arguments.Add(outputPath);

        return arguments;
    }

    /// <summary>What the cut tells libx264 when the project does not tune it itself.</summary>
    internal const string X264Tuning = "aq-mode=3:aq-strength=1.3:deblock=-2,-2:psy-rd=1.0,0.25";

    /// <summary>
    /// Whether <see cref="X264Tuning"/> is added: the encoder is libx264 and the project's own arguments say
    /// nothing about x264's parameters or its adaptive quantisation.
    /// </summary>
    private bool TunesAdaptiveQuantisation
        => string.Equals(_options.VideoCodec, CutOptions.DefaultVideoCodec, StringComparison.OrdinalIgnoreCase)
            && !_options.ExtraArgs.Any(a => a is "-x264-params" or "-x264opts" or "-aq-mode");
}
