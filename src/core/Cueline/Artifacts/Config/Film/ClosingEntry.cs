using System.Text.Json.Serialization;

namespace Cueline.Artifacts;

/// <summary>
/// What comes after the recording: <c>"look": { "closing": { "card": { "seconds": 3 }, "video": "{assets}/outro.mp4" } }</c>.
/// </summary>
internal sealed record ClosingEntry
{
    /// <summary>
    /// The end slate, as <c>look.outro</c> describes it. Left out, the slate is <c>look.outro</c>'s;
    /// written as <c>null</c>, there is none — whatever <c>look.outro</c> says.
    /// </summary>
    public OutroEntry? Card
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

    private readonly OutroEntry? _card;

    /// <summary>A video of the project's own played last, after the slate, or <c>null</c> for none.</summary>
    public string? Video { get; init; }
}
