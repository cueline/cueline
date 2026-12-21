namespace Cueline.Cli;

/// <summary>One display.</summary>
/// <param name="X">Its left edge on the desktop, in physical pixels.</param>
/// <param name="Y">Its top edge.</param>
/// <param name="Width">Its width in physical pixels.</param>
/// <param name="Height">Its height.</param>
/// <param name="ScalePercent">Its scaling — 100, 125, 150 — or <c>null</c> when unknown.</param>
/// <param name="Primary">Whether it is the primary display, the one at (0, 0).</param>
/// <param name="WorkWidth">How wide the part not taken by the taskbar is, or <c>null</c> for all of it.</param>
/// <param name="WorkHeight">How tall that part is, or <c>null</c> for all of it.</param>
internal sealed record DisplayInfo(int X, int Y, int Width, int Height, int? ScalePercent, bool Primary, int? WorkWidth = null, int? WorkHeight = null);
