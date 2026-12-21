using System.Text.Json.Serialization;

namespace Cueline.Artifacts;

/// <summary>
/// What comes before the recording: <c>"look": { "opening": { "video": "{assets}/intro.mp4", "card": { "seconds": 2.5 } } }</c>.
/// </summary>
internal sealed record OpeningEntry
{
    /// <summary>
    /// A video of the project's own played first, before the card — a channel's ident, say — or
    /// <c>null</c> for none. A bare name is looked for in the assets folder.
    /// </summary>
    public string? Video { get; init; }

    /// <summary>
    /// The title card, as <c>look.bumper</c> describes it. Left out, the card is <c>look.bumper</c>'s;
    /// written as <c>null</c>, there is none — whatever <c>look.bumper</c> says — so a variant can take
    /// the card away from a project that writes it as <c>look.bumper</c>.
    /// </summary>
    public BumperEntry? Card
    {
        get => _card;
        init
        {
            _card = value;
            CardGiven = true;
        }
    }

    /// <summary>Whether <see cref="Card"/> was written at all — <c>null</c> included — rather than left out.</summary>
    [JsonIgnore]
    public bool CardGiven { get; private init; }

    private readonly BumperEntry? _card;
}
