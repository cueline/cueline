namespace Cueline.Render;

/// <summary>Where the camera is told to look, from a moment of the finished film on.</summary>
internal readonly record struct CameraAim(int AtMs, Rect Box);
