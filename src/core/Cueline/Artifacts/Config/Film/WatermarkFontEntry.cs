namespace Cueline.Artifacts;

/// <summary>
/// The type of a watermark that says something:
/// <c>"font": { "family": "Inter", "sizePx": 20, "color": "#ffffff", "weight": "600" }</c>.
/// </summary>
internal sealed record WatermarkFontEntry
{
    /// <summary>A CSS font family; the brand's body font when left out.</summary>
    public string? Family { get; init; }

    /// <summary>The size of the title line in pixels of the recorded picture; the notice is drawn at three quarters of it. 22 when left out.</summary>
    public double? SizePx { get; init; }

    /// <summary>A CSS colour; the brand's text colour, or white, when left out.</summary>
    public string? Color { get; init; }

    /// <summary>A CSS font weight of the title line (<c>"400"</c>, <c>"600"</c>, <c>"bold"</c>); 600 when left out.</summary>
    public string? Weight { get; init; }
}
