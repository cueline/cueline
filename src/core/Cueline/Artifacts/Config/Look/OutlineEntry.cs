namespace Cueline.Artifacts;

/// <summary>
/// The frame the <c>"outline"</c> highlight draws round the target of a step, under
/// <c>"look": { "outline": ... }</c>.
/// <para>
/// Every field may be left out; what is left out keeps the default frame — red, three
/// pixels wide, held for 1100 ms and faded over 380 ms — so a project that says nothing films exactly
/// what it filmed before.
/// </para>
/// </summary>
internal sealed record OutlineEntry
{
    /// <summary>The frame's colour, <c>#rrggbb</c> or <c>#rgb</c>; red (or the brand's accent) when left out.</summary>
    public string? Color { get; init; }

    /// <summary>How thick the frame is, in CSS pixels; 3 when left out.</summary>
    public int? WidthPx { get; init; }

    /// <summary>How long the frame stays up before it starts to fade, in milliseconds; 1100 when left out.</summary>
    public int? HoldMs { get; init; }

    /// <summary>How long the frame takes to fade out, in milliseconds; 380 when left out.</summary>
    public int? FadeMs { get; init; }
}
