using System.Globalization;

namespace Cueline.Render;

/// <summary>
/// The times on a subtitle cue, written and read the one way the subtitle files and the joined film's
/// subtitles share, invariantly: a comma would be read as a different field.
/// </summary>
internal static class CueTimes
{
    private const string VttFormat = @"hh\:mm\:ss\.fff";

    /// <summary>WebVTT: hours:minutes:seconds.milliseconds, with a dot.</summary>
    public static string Vtt(int ms)
        => TimeSpan.FromMilliseconds(ms).ToString(VttFormat, CultureInfo.InvariantCulture);

    /// <summary>SubRip: hours:minutes:seconds,milliseconds, with a comma whatever the locale.</summary>
    public static string Srt(int ms)
        => TimeSpan.FromMilliseconds(ms).ToString(@"hh\:mm\:ss\,fff", CultureInfo.InvariantCulture);

    /// <summary>A clock a person reads, in whole seconds rounded down: <c>mm:ss</c>, or <c>h:mm:ss</c> with <paramref name="hours"/>.</summary>
    public static string Clock(int ms, bool hours)
        => TimeSpan.FromSeconds(Math.Max(0, ms) / 1000).ToString(hours ? @"h\:mm\:ss" : @"mm\:ss", CultureInfo.InvariantCulture);

    /// <summary>ASS: hours:minutes:seconds.centiseconds, with a dot.</summary>
    public static string Ass(int ms)
    {
        var time = TimeSpan.FromMilliseconds(Math.Max(0, ms));

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}.{time.Milliseconds / 10:00}");
    }

    /// <summary>Reads a WebVTT time, with or without its hours.</summary>
    public static bool TryReadVtt(string stamp, out int ms)
    {
        var parsed = TimeSpan.TryParseExact(stamp, [VttFormat, @"mm\:ss\.fff"], CultureInfo.InvariantCulture, out var at);
        ms = parsed ? (int)at.TotalMilliseconds : 0;

        return parsed;
    }
}
