namespace Cueline.Render;

/// <summary>
/// A video of the project's own joined before or after the film — a channel's ident, a sign-off.
/// <para>
/// Encoded with the film, in the same pass: brought to the film's size (fitted, the rest padded), its
/// rate and its pixel shape, and its sound — when it has any — resampled and laid where it plays. A video
/// with no sound plays over silence.
/// </para>
/// </summary>
/// <param name="File">The video, as a path that can be opened from here.</param>
/// <param name="Ms">How long it plays: its own length, measured before the plan is made.</param>
/// <param name="HasAudio">Whether it has sound to keep. A video without any is not asked for its sound, which ffmpeg would refuse.</param>
internal sealed record DressingVideoOptions(string File, int Ms, bool HasAudio);
