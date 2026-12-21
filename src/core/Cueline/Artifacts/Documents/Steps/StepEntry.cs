namespace Cueline.Artifacts;

/// <summary>
/// One position in the story. <see cref="N"/> is absent for off-camera work, which has no place on
/// the film's timeline and therefore no number for anything to be keyed to.
/// </summary>
/// <param name="N">Which step this is, or absent for off-camera work.</param>
/// <param name="Kind">What this position is: an action, a still, or off-camera work.</param>
/// <param name="Lines">What it says, per language, or absent when it says nothing anywhere.</param>
/// <param name="CloseUp">
/// Whether the camera closes in on this step, or absent when it does not.
/// <para>
/// A property of the story rather than of the run, so it travels here and not in the timeline —
/// the same recording can be cut with or without it. Absent rather than false, because a file with
/// a line of nothing against every step is a file nobody reads.
/// </para>
/// </param>
/// <param name="HoldMs">
/// How long the step stayed on screen after its action and its sentence were both done, or absent
/// when it did not.
/// <para>
/// Here because it moves the still picture: a hold is the story saying the screen was not finished
/// when the words were, so the settled moment is on the far side of it. The waiting itself already
/// happened during the recording and is in the timeline like any other time.
/// </para>
/// </param>
/// <param name="Inset">
/// The small picture this step shows in a corner of the film, or absent when it shows none.
/// </param>
/// <param name="Clip">
/// The video a clip step plays in place of the screen, as the story named it, or absent for every
/// other kind of step.
/// </param>
/// <param name="ClipSeconds">How much of the clip to play, or absent for the default.</param>
/// <param name="ClipSound">
/// Whether the clip's own sound is heard where it plays, or absent for a silent clip (never false).
/// </param>
/// <param name="Agenda">
/// Whether this clip step is a slate of the chapters to come, drawn by Cueline when the film is cut,
/// or absent for every other step. Such a step has no <paramref name="Clip"/>.
/// </param>
/// <param name="Since">The release the chapter this step opens is new in, or absent.</param>
/// <param name="Anchor">
/// What the step is called in links into the guide, or absent when its number is used. See
/// <c>Step.Anchor</c>.
/// </param>
internal sealed record StepEntry(
    int? N,
    string Kind,
    IReadOnlyDictionary<string, LineEntry>? Lines,
    bool? CloseUp = null,
    int? HoldMs = null,
    InsetEntry? Inset = null,
    string? Clip = null,
    double? ClipSeconds = null,
    bool? Agenda = null,
    string? Since = null,
    string? Anchor = null,
    bool? ClipSound = null);
