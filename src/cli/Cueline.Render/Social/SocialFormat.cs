namespace Cueline.Render;

/// <summary>
/// A version of the film for a feed rather than a player: the same recording, framed for a phone held
/// upright (<see cref="Vertical"/> — Reels, Shorts, TikTok) or for a square post (<see cref="Square"/>
/// — LinkedIn), with the subtitles burned into the picture, because a feed plays without sound.
/// </summary>
/// <param name="Name">What <c>"encoding.formats"</c> and <c>--formats</c> call it, and what the file is suffixed with.</param>
/// <param name="Width">How wide the version is.</param>
/// <param name="Height">How tall.</param>
/// <param name="FontSize">How large the burned subtitles are, in pixels of this version.</param>
/// <param name="LineChars">
/// About how many characters fit on one line of them — what a subtitle is cut to, two lines at a time.
/// </param>
/// <param name="BottomMarginShare">
/// How far above the bottom edge the subtitles sit, as a share of the height: clear of what the
/// platform lays over the bottom of a video (the caption, the buttons, the progress bar).
/// </param>
internal sealed record SocialFormat(string Name, int Width, int Height, int FontSize, int LineChars, double BottomMarginShare)
{
    /// <summary>
    /// 1080×1920. The subtitles a fifth of the way up: below that is where Reels, Shorts and TikTok
    /// put the account name, the caption and the progress bar.
    /// </summary>
    public static readonly SocialFormat Vertical = new("vertical", 1080, 1920, 64, 26, 0.22);

    /// <summary>1080×1080. A feed lays less over a square post, so the subtitles sit lower.</summary>
    public static readonly SocialFormat Square = new("square", 1080, 1080, 52, 32, 0.07);

    /// <summary>Every version there is, in the order they are made.</summary>
    public static readonly IReadOnlyList<SocialFormat> All = [Vertical, Square];

    /// <summary>The file this version is written to, beside the film: <c>&lt;slug&gt;-&lt;lang&gt;.vertical.mp4</c>.</summary>
    public string FileFor(string filmName) => $"{filmName}.{Name}.mp4";

    /// <summary>
    /// The versions asked for, by name, each once and in the order of <see cref="All"/> — or a sentence
    /// naming the one that is not a version. Empty asks for none, which is what a project gets unless
    /// it says otherwise: a version is a second encode of every film.
    /// </summary>
    /// <param name="names">What <c>"encoding.formats"</c> or <c>--formats</c> said.</param>
    /// <param name="from">Where they were said, for the message: <c>"encoding.formats" in cueline.json</c>.</param>
    public static IReadOnlyList<SocialFormat> Parse(IEnumerable<string>? names, string from)
    {
        var asked = new HashSet<string>(StringComparer.Ordinal);

        foreach (var raw in names ?? [])
        {
            var name = raw?.Trim().ToLowerInvariant() ?? string.Empty;

            if (name.Length == 0)
                continue;

            if (All.All(f => f.Name != name))
                throw new RenderException(
                    $"{from} names \"{raw}\", which is not a format. There are {string.Join(" and ", All.Select(f => $"\"{f.Name}\""))}.");

            asked.Add(name);
        }

        return [.. All.Where(f => asked.Contains(f.Name))];
    }

    /// <summary>
    /// Reads <c>--formats vertical,square</c>: a comma-separated list, or <c>none</c> to make none
    /// whatever <c>cueline.json</c> says.
    /// </summary>
    public static IReadOnlyList<SocialFormat> ParseOption(string option)
    {
        ArgumentNullException.ThrowIfNull(option);

        return option.Trim().Equals("none", StringComparison.OrdinalIgnoreCase)
            ? []
            : Parse(option.Split(','), "--formats");
    }
}
