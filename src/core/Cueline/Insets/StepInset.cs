namespace Cueline;

/// <summary>
/// The small picture a step shows in a corner of the film: what it shows, where, how large and
/// with what caption. Set with <see cref="Step.Inset"/>.
/// </summary>
/// <param name="Source">What it shows.</param>
/// <param name="Position">Where, or <c>null</c> for the project's default (<c>look.inset.position</c>).</param>
/// <param name="Size">How wide, as a share of the film's width, or <c>null</c> for the project's default.</param>
/// <param name="Caption">A line under the picture, or <c>null</c> for none.</param>
public sealed record StepInset(InsetSource Source, InsetPosition? Position, double? Size, string? Caption);
