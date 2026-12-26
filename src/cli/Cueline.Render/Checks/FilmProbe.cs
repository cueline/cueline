using System.Globalization;
using System.Text.Json;

using Cueline.Render.Speech;

namespace Cueline.Render;

/// <summary>What a clip or a finished film says about itself, asked of ffprobe — which ships with ffmpeg.</summary>
internal sealed class FilmProbe(string command = FfmpegCommands.Ffprobe) : IDurationProbe
{
    /// <summary>How long a file lasts, in milliseconds: the longer of its picture and its sound.</summary>
    public async Task<int> MeasureAsync(string path, CancellationToken cancellationToken)
    {
        var text = await ValueAsync(path, "format=duration", select: null, cancellationToken);

        return Seconds(text) is { } seconds
            ? FfmpegValues.Ms(seconds)
            : throw new RenderException($"ffprobe reported '{text.Trim()}' as the length of '{path}'.");
    }

    /// <summary>How long a film's picture lasts, in seconds, or <c>null</c> when ffprobe cannot say.</summary>
    public async Task<double?> VideoSecondsAsync(string path, CancellationToken cancellationToken = default)
        => Seconds(await ValueAsync(path, "stream=duration", select: "v:0", cancellationToken));

    /// <summary>The chapters inside a film, each with where it starts and ends, in order.</summary>
    public async Task<IReadOnlyList<(string Title, int StartMs, int EndMs)>> ChaptersAsync(string path, CancellationToken cancellationToken = default)
        => ReadChapters(await ExternalTool.RunAsync(
            command, ["-v", "error", "-show_chapters", "-of", "json", path], input: null, cancellationToken));

    /// <summary>How long the end slate the film was cut with lasts, as the cutter wrote it into the film, or 0.</summary>
    public async Task<int> TrailMsAsync(string path, CancellationToken cancellationToken = default)
        => ReadTrail(await ValueAsync(path, "format_tags=comment", select: null, cancellationToken));

    /// <summary>Who a finished film says reads its narration, or none.</summary>
    public async Task<IReadOnlyList<Cueline.Artifacts.VoiceNarrator>> NarratorsAsync(string path, CancellationToken cancellationToken = default)
        => NarrationNotice.Read((await ValueAsync(path, "format_tags=comment", select: null, cancellationToken)).Trim().Trim('"'));

    /// <summary>Whether a film has any sound at all.</summary>
    public async Task<bool> HasAudioAsync(string path, CancellationToken cancellationToken = default)
        => !string.IsNullOrWhiteSpace(await ValueAsync(path, "stream=index", select: "a", cancellationToken));

    /// <summary>The slate's length out of the film's comment. Internal so it can be checked without a film.</summary>
    internal static int ReadTrail(string comment)
    {
        var at = comment.IndexOf(Cutter.TrailTag, StringComparison.Ordinal);

        if (at < 0)
            return 0;

        var digits = new string([.. comment[(at + Cutter.TrailTag.Length)..].TakeWhile(char.IsAsciiDigit)]);

        return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var ms) ? ms : 0;
    }

    /// <summary>The chapters out of ffprobe's JSON. Internal so it can be checked without a film.</summary>
    internal static IReadOnlyList<(string Title, int StartMs, int EndMs)> ReadChapters(string json)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
        var chapters = new List<(string, int, int)>();

        if (!document.RootElement.TryGetProperty("chapters", out var list) || list.ValueKind != JsonValueKind.Array)
            return chapters;

        foreach (var chapter in list.EnumerateArray())
        {
            var title = chapter.TryGetProperty("tags", out var tags) && tags.TryGetProperty("title", out var name)
                ? name.GetString() ?? string.Empty
                : string.Empty;

            chapters.Add((title, Ms(chapter, "start_time"), Ms(chapter, "end_time")));
        }

        return chapters;
    }

    private Task<string> ValueAsync(string path, string entries, string? select, CancellationToken cancellationToken)
        => ExternalTool.RunAsync(
            command,
            ["-v", "error", .. select is null ? [] : (string[])["-select_streams", select], "-show_entries", entries, "-of", "csv=p=0", path],
            input: null,
            cancellationToken);

    private static int Ms(JsonElement chapter, string name)
        => chapter.TryGetProperty(name, out var value) && Seconds(value.GetString()) is { } seconds ? FfmpegValues.Ms(seconds) : 0;

    /// <summary>
    /// Seconds as ffprobe writes them, read invariantly: with a Polish or German locale "1.84" reads as
    /// 184, and a two-second sentence becomes a three-minute pause.
    /// </summary>
    private static double? Seconds(string? text)
        => double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) ? seconds : null;
}
