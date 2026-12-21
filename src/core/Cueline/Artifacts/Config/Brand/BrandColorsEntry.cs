namespace Cueline.Artifacts;

/// <summary>The brand's colours, each <c>#rrggbb</c> or <c>#rgb</c>, or <c>null</c> for Cueline's own.</summary>
internal sealed record BrandColorsEntry
{
    /// <summary>Behind everything.</summary>
    public string? Background { get; init; }

    /// <summary>Behind cards and panels, on top of the background.</summary>
    public string? Surface { get; init; }

    /// <summary>Text.</summary>
    public string? Text { get; init; }

    /// <summary>Text that says less: captions, dates.</summary>
    public string? Muted { get; init; }

    /// <summary>What stands out: links, highlights, buttons.</summary>
    public string? Accent { get; init; }
}
