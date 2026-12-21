namespace Cueline.Artifacts;

/// <summary>
/// The project's own face: <c>"brand": { "name": "Acme", "logo": "{assets}/logo.svg", "colors": { "accent": "#f43f5e" } }</c>.
/// <para>
/// The one source of style for everything Cueline draws: the title card, the end slate, the agenda,
/// the mark in the corner, the guide and the index of films — see <see cref="BrandStyle"/>. A role left
/// out is Cueline's own, and a project without <c>"brand"</c> looks exactly as it always has. The
/// colours a project declares also tint the marks drawn on the recording, unless <c>"look"</c> names
/// their own — see <see cref="BrandMarks"/>.
/// </para>
/// </summary>
internal sealed record BrandEntry
{
    /// <summary>The product's name, as it is written.</summary>
    public string? Name { get; init; }

    /// <summary>The logo, relative to the project or with <c>{assets}</c>; a picture any browser shows.</summary>
    public string? Logo { get; init; }

    /// <summary>The colours. See <see cref="BrandColorsEntry"/>.</summary>
    public BrandColorsEntry Colors { get; init; } = new();

    /// <summary>The fonts. See <see cref="BrandFontsEntry"/>.</summary>
    public BrandFontsEntry Fonts { get; init; } = new();

    /// <summary>A style sheet of the project's own, laid over Cueline's on the pages it draws.</summary>
    public string? Css { get; init; }
}
