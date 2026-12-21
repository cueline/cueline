namespace Cueline;

/// <summary>
/// One position in a read story, with the number it ended up with.
/// <para>
/// <see cref="Number"/> is <c>null</c> for off-camera work, which is the whole point of off-camera
/// work: it has no place on the film's timeline, so it cannot have a number, so no narration or
/// timing can ever be keyed to it.
/// </para>
/// </summary>
/// <param name="Number">The step's number in the film, or <c>null</c> for off-camera work.</param>
/// <param name="Step">The step itself.</param>
public sealed record StoryStep(int? Number, Step Step);
