namespace Cueline.Artifacts;

/// <summary>
/// A mark laid over every frame.
/// <para>
/// A picture, never text. Drawing text needs an ffmpeg built with freetype and a font found by
/// path, and neither is something a build machine reliably has — a film that fails to render
/// because of a missing font is a worse outcome than no mark at all.
/// </para>
/// </summary>
internal sealed record WatermarkEntry
{
    /// <summary>
    /// The picture, relative to the project. Anything with transparency: usually a PNG.
    /// <para>
    /// For a mark that is a logo and the same in every language. When the mark has to say
    /// something — the film's title, a legal notice — use <see cref="Page"/> or
    /// <see cref="Notice"/> instead; the two are exclusive, and a project that sets both gets the
    /// picture.
    /// </para>
    /// </summary>
    public string File { get; init; } = string.Empty;

    /// <summary>
    /// A project's own HTML for the mark, relative to the project, photographed once per language.
    /// <para>
    /// <c>{title}</c>, <c>{notice}</c> and <c>{language}</c> are replaced. Leave it unset and set
    /// <see cref="Notice"/> to get the one Cueline ships: the film's title over whatever the
    /// project wants to say about rights.
    /// </para>
    /// </summary>
    public string? Page { get; init; }

    /// <summary>
    /// What the mark says under the title, per language — usually who owns the film.
    /// <para>
    /// Per language because that is what it is for. A notice reading "All rights reserved" on the
    /// German cut is the kind of thing nobody notices until a lawyer does.
    /// </para>
    /// </summary>
    public Dictionary<string, string> Notice { get; init; } = [];

    /// <summary>
    /// Where it sits: <c>top-left</c>, <c>top-center</c>, <c>top-right</c>, <c>middle-left</c>,
    /// <c>center</c>, <c>middle-right</c>, <c>bottom-left</c>, <c>bottom-center</c> or
    /// <c>bottom-right</c>. A mark that says something is aligned to the same side.
    /// </summary>
    public string Position { get; init; } = "bottom-right";

    /// <summary>
    /// The plate behind a mark that says something, as a CSS colour (<c>#000000aa</c>,
    /// <c>rgba(0,0,0,.4)</c>), or <c>"none"</c> for no plate at all. Left out, the plate Cueline has
    /// always drawn — in the brand's surface colour when the project declares one. Not read for a
    /// picture (<see cref="File"/>) or a project's own <see cref="Page"/>.
    /// </summary>
    public string? Background { get; init; }

    /// <summary>
    /// The type of a mark that says something. Left out, or any field of it left out, the brand's
    /// body font and text colour when the project declares them, otherwise Cueline's default.
    /// Not read for a picture (<see cref="File"/>) or a project's own <see cref="Page"/>.
    /// </summary>
    public WatermarkFontEntry? Font { get; init; }

    /// <summary>
    /// Whether the mark steps aside while a step's target lies under it: for that step it moves to
    /// the nearest place where it covers nothing the step touches — the other side of the same edge,
    /// then the other edge, then the opposite corner — and comes back after. Off unless turned on.
    /// </summary>
    public bool Dodge { get; init; }

    /// <summary>How solid it is, from nothing to fully opaque.</summary>
    public double Opacity { get; init; } = 0.7;

    /// <summary>
    /// How tall, as a share of the film's height. Stated this way rather than in pixels so that the
    /// same project rendered at 720 and at 1080 puts the same-looking mark on both.
    /// </summary>
    public double HeightPercent { get; init; } = 6;

    /// <summary>How far from the edges, in pixels.</summary>
    public int MarginPx { get; init; } = 32;
}
