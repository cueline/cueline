namespace Cueline.Render;

/// <summary>
/// A rectangle inside a frame, as shares of its width and height.
/// <para>
/// Shares rather than pixels so that the same plan describes the same place whatever size the film
/// was cut at — and so that the plan, which knows nothing about encoders, does not have to.
/// </para>
/// </summary>
internal readonly record struct ControlBox(double X, double Y, double Width, double Height);
