using System.Globalization;

namespace Cueline.Artifacts;

/// <summary>A colour as <c>cueline.json</c> writes it: <c>#rrggbb</c> or <c>#rgb</c>.</summary>
internal static class HexColor
{
    /// <summary>
    /// The six hex digits of <paramref name="color"/>, in lower case and with <c>#rgb</c> spelt out, or
    /// <c>null</c> when it is not a colour.
    /// </summary>
    public static string? Digits(string color)
    {
        // One '#' at most: "##abc" is a typo, not a colour.
        var hex = color.Trim() is ['#', .. var rest] ? rest : color.Trim();

        if (hex.Length == 3)
            hex = string.Concat(hex.Select(c => new string(c, 2)));

        // Every character a hex digit: parsing alone would let a space through, as in "# abcde".
        return hex.Length == 6 && hex.All(char.IsAsciiHexDigit)
            ? hex.ToLowerInvariant()
            : null;
    }

    /// <summary>
    /// Whether <paramref name="color"/> is written exactly as <c>cueline.json</c> keeps it: <c>#</c> and three
    /// or six hex digits, nothing around them — stricter than <see cref="Digits"/>, which also reads a
    /// colour without its <c>#</c>.
    /// </summary>
    public static bool IsWritten(string color)
        => color is ['#', .. var digits] && digits.Length is 3 or 6 && digits.All(char.IsAsciiHexDigit);

    /// <summary>The red, green and blue of <paramref name="color"/>, or <c>null</c> when it is not a colour.</summary>
    public static (byte R, byte G, byte B)? Rgb(string color)
    {
        if (Digits(color) is not { } hex)
            return null;

        var value = int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        return ((byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    /// <summary>The red, green and blue of a colour <c>cueline.json</c> gives under <paramref name="key"/>.</summary>
    /// <exception cref="CuelineException"><paramref name="color"/> is not a colour; the message names the key.</exception>
    public static (byte R, byte G, byte B) Required(string color, string key)
        => Rgb(color) ?? throw new CuelineException($"cueline.json: \"{key}\" is \"{color}\"; write it as #rrggbb or #rgb.");

    /// <summary>A colour as CSS writes it: <c>#rrggbb</c>, lower case.</summary>
    public static string Css(byte r, byte g, byte b) => $"#{r:x2}{g:x2}{b:x2}";

    /// <summary>
    /// How light <paramref name="color"/> looks, 0 (black) to 255 (white), by the Rec. 601 weights —
    /// what picks dark type for a light card and the darker of two brand colours.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="color"/> is not a colour.</exception>
    public static double Luminance(string color)
        => Rgb(color) is var (r, g, b)
            ? (0.299 * r) + (0.587 * g) + (0.114 * b)
            : throw new ArgumentException($"'{color}' is not a colour.", nameof(color));
}
