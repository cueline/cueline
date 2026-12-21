using System.Globalization;

namespace Cueline.Render.Speech;

/// <summary>
/// How fast a voice reads, written once and understood by every service: <c>"-8%"</c>,
/// <c>"+10%"</c>, or a multiplier such as <c>"0.92"</c>. Each service has its own word for this; one
/// setting serves all.
/// </summary>
internal static class SpeechRate
{
    /// <summary>The rate as a multiplier of the voice's own pace — <c>"-8%"</c> is <c>0.92</c>.</summary>
    public static bool TryMultiplier(string? rate, out double multiplier)
    {
        multiplier = 1;

        if (string.IsNullOrWhiteSpace(rate))
            return false;

        var text = rate.Trim();

        if (text.EndsWith('%'))
        {
            if (!double.TryParse(text[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var percent))
                return false;

            multiplier = 1 + (percent / 100);
        }
        else if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out multiplier))
        {
            return false;
        }

        return multiplier > 0 && double.IsFinite(multiplier);
    }

    /// <summary>The multiplier, for a rate already checked when the configuration was read.</summary>
    public static double Multiplier(string rate)
        => TryMultiplier(rate, out var multiplier)
            ? multiplier
            : throw new RenderException($"'{rate}' is not a rate. Write it as \"-8%\", \"+10%\" or \"0.92\".");
}
