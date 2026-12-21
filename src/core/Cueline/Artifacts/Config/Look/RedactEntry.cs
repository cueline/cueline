using System.Text.Json.Serialization;

namespace Cueline.Artifacts;

/// <summary>
/// Data covered in every film: <c>"look": { "redact": { "patterns": ["email"], "selectors": ["[data-secret]"] } }</c>.
/// <para>
/// So a film recorded on near-real data can be published. Covered in the page — or by a window over
/// the desktop — before anything is recorded, so the film, the guide's pictures and every inset show
/// the cover and none of them ever held what was under it. Deterministic: what is named is covered,
/// and nothing reads the picture to guess.
/// </para>
/// </summary>
internal sealed record RedactEntry
{
    /// <summary>CSS selectors whose elements are covered, in browser films.</summary>
    public string[] Selectors { get; init; } = [];

    /// <summary>
    /// Text covered wherever it appears on the page, in browser films: a preset — <c>email</c>,
    /// <c>token</c>, <c>iban</c>, <c>card</c> — or a regular expression.
    /// </summary>
    public string[] Patterns { get; init; } = [];

    /// <summary>Desktop controls covered, by AutomationId, in desktop films.</summary>
    public string[] AutomationIds { get; init; } = [];

    /// <summary><c>"box"</c> (a solid block, the default) or <c>"blur"</c>.</summary>
    public string Style { get; init; } = "box";

    /// <summary>
    /// The block's colour, or the blur's tint, <c>#rrggbb</c> or <c>#rgb</c>. Left out, the darker of the
    /// brand's declared background and text (see <see cref="BrandMarks.Cover"/>), else <c>#111111</c>.
    /// </summary>
    public string Color
    {
        get => _color;
        init
        {
            _color = value;
            ColorGiven = true;
        }
    }

    /// <summary>Whether <see cref="Color"/> was written, rather than left to the brand or the default.</summary>
    [JsonIgnore]
    public bool ColorGiven { get; private init; }

    private readonly string _color = "#111111";
}
