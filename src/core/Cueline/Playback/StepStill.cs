namespace Cueline;

/// <summary>
/// The still pictures of one step, taken during the run for the written guide.
/// </summary>
/// <param name="File">The whole screen, relative to the folder the run's files go in.</param>
/// <param name="Control">The control the step touched, on its own, or <c>null</c> when it touched nothing worth cropping to.</param>
public sealed record StepStill(string File, string? Control = null);
