using System.Globalization;
using System.Text.RegularExpressions;

namespace Cueline.Render.Scan;

/// <summary>
/// Reads a finished film for secrets: a step before publishing, and the second line of defence after
/// the frame guard and redaction.
/// <para>
/// Frames are taken where the picture changes — ffmpeg's scene detection, <c>gt(scene,0.1)</c> —
/// and at least every <see cref="EverySeconds"/> seconds whatever happens, so a still screen with
/// an address on it is read too. The first frame after the fade from black and the film's last
/// frame are always read, however short the film. Each is read with OCR, each line goes through
/// <see cref="SecretDetectors"/>, and what the project allows in <c>"encoding.secretScan.allow"</c>
/// is let through. The same thing seen in many frames is one finding, with when it first showed.
/// </para>
/// <para>
/// <b>OCR misses things.</b> Small or styled text, a token half off screen: a clean report means
/// nothing was <i>read</i>, not that nothing is there. That is why this comes after the frame guard
/// and redaction, never instead of them.
/// </para>
/// </summary>
internal sealed partial class SecretScan(ITextReader reader, IReadOnlyList<string>? allow = null, string ffmpeg = FfmpegCommands.Ffmpeg)
{
    /// <summary>The longest stretch without a frame being read, in seconds.</summary>
    public const int EverySeconds = 3;

    /// <summary>How much the picture must change for ffmpeg to call it a new scene.</summary>
    public const string SceneThreshold = "0.1";

    private readonly ITextReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly IReadOnlyList<Regex> _allowed = Compile(allow ?? []);

    /// <summary>
    /// The allowlist, compiled: each entry a regular expression matched against the whole of what was
    /// seen, case ignored. A pattern that is not one stops the scan with the pattern named.
    /// </summary>
    public static IReadOnlyList<Regex> Compile(IReadOnlyList<string> patterns)
    {
        ArgumentNullException.ThrowIfNull(patterns);

        return [.. patterns.Select(p =>
        {
            try
            {
                return new Regex($"^(?:{p})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
            }
            catch (ArgumentException ex)
            {
                throw new RenderException($"\"encoding.secretScan.allow\" has \"{p}\", which is not a regular expression: {ex.Message}");
            }
        })];
    }

    /// <summary>Whether the allowlist lets <paramref name="value"/> through.</summary>
    public bool Allows(string value) => _allowed.Any(a => Matches(a, value));

    /// <summary>A pattern that takes too long on a value has not allowed it: a finding too many beats a secret let through.</summary>
    private static bool Matches(Regex pattern, string value)
    {
        try
        {
            return pattern.IsMatch(value);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    /// <summary>Scans a film, working in <paramref name="temporary"/> (the system's folder when <c>null</c>).</summary>
    public async Task<SecretReport> ScanAsync(string film, string? temporary = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(film);

        if (!File.Exists(film))
            throw new RenderException($"There is no film at '{film}' to scan.");

        var folder = Path.Combine(temporary ?? Path.GetTempPath(), $"cueline-scan-{Guid.NewGuid():N}");

        Directory.CreateDirectory(folder);

        try
        {
            var frames = await SampleAsync(film, folder, cancellationToken);
            var read = new List<(int Ms, IReadOnlyList<string> Lines)>();

            foreach (var (ms, path) in frames)
            {
                try
                {
                    read.Add((ms, await _reader.ReadLinesAsync(path, cancellationToken)));
                }
                catch (Exception ex) when (ex is not (RenderException or OperationCanceledException))
                {
                    // WinRT says what went wrong in exceptions of its own; one sentence is what reaches the user.
                    throw new RenderException($"{_reader.Name} could not read a frame of '{film}': {ex.Message}", ex);
                }
            }

            var (findings, allowedCount) = Find(read);

            return new SecretReport(film, _reader.Name, frames.Count, findings, allowedCount);
        }
        finally
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A frame the OCR still holds open: the scan's own result, or its own error, matters
                // more than a temporary folder left in the cache.
            }
        }
    }

    /// <summary>
    /// What the text read off each frame contains, one finding per thing however many frames it is
    /// in — and how many matches the allowlist let through.
    /// </summary>
    public (IReadOnlyList<SecretFinding> Findings, int Allowed) Find(IReadOnlyList<(int Ms, IReadOnlyList<string> Lines)> frames)
    {
        ArgumentNullException.ThrowIfNull(frames);

        var seen = new Dictionary<(string Kind, string Value), SecretFinding>();
        var order = new List<(string, string)>();
        var allowedCount = 0;

        for (var i = 0; i < frames.Count; i++)
        {
            var (ms, lines) = frames[i];

            foreach (var match in lines.SelectMany(SecretDetectors.Find).DistinctBy(m => (m.Kind, m.Value)))
            {
                if (Allows(match.Value))
                {
                    allowedCount++;
                    continue;
                }

                var key = (match.Kind, match.Value);

                if (seen.TryGetValue(key, out var known))
                {
                    seen[key] = known with { LastMs = ms, Frames = known.Frames + 1 };
                    continue;
                }

                seen[key] = new SecretFinding(match.Kind, match.Masked, ms, ms, i + 1, 1);
                order.Add(key);
            }
        }

        return ([.. order.Select(k => seen[k])], allowedCount);
    }

    /// <summary>
    /// The frames to read, with the moment of each: every scene change, at least one every
    /// <see cref="EverySeconds"/> seconds, the first after the fade from black and the last. Small pictures are doubled first — OCR reads twelve-pixel
    /// interface text far better at twice the size.
    /// </summary>
    private async Task<IReadOnlyList<(int Ms, string Path)>> SampleAsync(string film, string folder, CancellationToken cancellationToken)
    {
        // The film's first frame is black (Cutter fades in from it), and the fade is too gradual to be a
        // scene change: without the first fully visible frame a short film would be read as black only.
        var fadedIn = FfmpegValues.Seconds(Cutter.FromBlackMs);
        var select = $"select='gt(scene,{SceneThreshold})+isnan(prev_selected_t)+gte(t,{fadedIn})*lt(prev_selected_t,{fadedIn})" +
            $"+gte(t-prev_selected_t,{EverySeconds})'";
        var scale = "scale='if(lt(iw,1600),iw*2,iw)':-2:flags=lanczos,showinfo";
        var error = await RunAsync(
            ffmpeg,
            [
                "-hide_banner", "-nostats", "-v", "info",
                "-i", film,
                "-vf", $"{select},{scale}",
                "-fps_mode", "vfr",
                Path.Combine(folder, "frame-%05d.png"),
            ],
            cancellationToken);

        var times = Times(error);
        var files = Directory.GetFiles(folder, "frame-*.png").Order(StringComparer.Ordinal).ToList();

        if (files.Count == 0)
            throw new RenderException($"No frame could be read from '{film}' to scan it.");

        // One line of showinfo per frame written, in order. Should they ever disagree, the frames
        // still get read; only the times would be guesses, so the count is checked rather than trusted.
        if (times.Count != files.Count)
            throw new RenderException(
                $"ffmpeg wrote {files.Count} frame(s) of '{film}' but described {times.Count}; the scan cannot say when each was.");

        var frames = times.Zip(files).ToList();

        // Which frame is the last cannot be said in the filter above. Only the film's tail is decoded,
        // each frame written over the one before; -copyts keeps the times those of the film.
        var last = Path.Combine(folder, "last.png");
        var tail = Times(await RunAsync(
            ffmpeg,
            [
                "-hide_banner", "-nostats", "-v", "info",
                "-copyts", "-sseof", $"-{EverySeconds}",
                "-i", film,
                "-an", "-vf", scale,
                "-fps_mode", "passthrough",
                "-update", "1",
                last,
            ],
            cancellationToken));

        if (tail.Count == 0 || !File.Exists(last))
            throw new RenderException($"The last frame of '{film}' could not be read to scan it.");

        if (tail[^1] > frames[^1].First)
            frames.Add((tail[^1], last));

        return frames;
    }

    private static List<int> Times(string error)
        => [.. ShowInfo().Matches(error)
            .Select(m => FfmpegValues.Ms(double.Parse(m.Groups["t"].Value, CultureInfo.InvariantCulture)))];

    /// <summary>Runs ffmpeg and returns what it said on its error stream, where showinfo writes.</summary>
    private static async Task<string> RunAsync(string command, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var process = ProgramStart.Start(
            ExternalTool.StartInfo(command, arguments, textOutput: false),
            ex => ex is null
                ? new RenderException($"'{command}' could not be started.")
                : new RenderException($"'{command}' is not on the PATH, and scanning a film needs it ({ex.Message}). Run 'cueline doctor'.", ex));

        using (process)
        using (cancellationToken.Register(() => ExternalTool.Stop(process)))
        {
            // Closed, not inherited: ffmpeg reads keys from the console it is given.
            process.StandardInput.Close();

            var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var error = await process.StandardError.ReadToEndAsync(cancellationToken);

            await output;
            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode != 0)
                throw new RenderException($"'{command}' could not read the film to scan it (exit code {process.ExitCode}): {error.Trim().Split('\n').LastOrDefault()}");

            return error;
        }
    }

    [GeneratedRegex(@"Parsed_showinfo_\d+.*?\bn:\s*\d+\s+pts:\s*-?\d+\s+pts_time:(?<t>-?[\d.]+)")]
    private static partial Regex ShowInfo();
}
