namespace Cueline.Render;

/// <summary>
/// A mark laid over every frame: a picture, where it goes and how solid it is.
/// <para>
/// A picture and never text. Drawing text needs an ffmpeg built with freetype and a font found by
/// path, and a film that fails to render on a build machine for want of a font is a worse outcome
/// than no mark at all.
/// </para>
/// </summary>
/// <param name="File">The picture, as a path that can be opened from here.</param>
/// <param name="Position">Which corner: top-left, top-right, bottom-left or bottom-right.</param>
/// <param name="Opacity">How solid, from nothing to one.</param>
/// <param name="HeightPercent">How tall, as a share of the film's height.</param>
/// <param name="MarginPx">How far from the edges.</param>
/// <param name="Dodge">Whether it steps aside while a step's target lies under it; see <see cref="WatermarkDodge"/>.</param>
internal sealed record WatermarkOptions(
    string File,
    string Position,
    double Opacity,
    double HeightPercent,
    int MarginPx,
    bool Dodge = false);
