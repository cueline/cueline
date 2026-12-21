namespace Cueline.Artifacts;

/// <summary>
/// The mark a click leaves: <c>"look": { "click": { "mark": "ripple", "color": "#f79256", "size": 64 } }</c>.
/// <para>
/// A click is the one action a viewer cannot see happen: the pointer stops, and a moment later the
/// screen is different. The ring is what says "this was pressed". Colour and size are a project's
/// own, because a red ring fits one product's palette and shouts in another's.
/// </para>
/// </summary>
internal sealed record ClickEntry
{
    /// <summary><c>"ripple"</c> (the default when the entry is there) or <c>"none"</c>.</summary>
    public string? Mark { get; init; }

    /// <summary>The ring's colour, <c>#rrggbb</c> or <c>#rgb</c>; red when left out.</summary>
    public string? Color { get; init; }

    /// <summary>How wide the ring grows, in pixels of the screen being recorded; 44 when left out.</summary>
    public int? Size { get; init; }
}
