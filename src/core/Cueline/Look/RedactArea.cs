namespace Cueline;

/// <summary>A fixed rectangle to cover, in the picture's own pixels.</summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">How wide it is.</param>
/// <param name="Height">How tall it is.</param>
public readonly record struct RedactArea(int X, int Y, int Width, int Height);
