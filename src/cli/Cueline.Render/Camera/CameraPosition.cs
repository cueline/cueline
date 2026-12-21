namespace Cueline.Render;

/// <summary>The window's top-left corner, from one frame on.</summary>
internal readonly record struct CameraPosition(int Frame, int X, int Y);
