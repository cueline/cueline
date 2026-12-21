namespace Cueline.Render;

/// <summary>
/// The card at the head of a film.
/// <para>
/// A picture and a length. It is photographed before the film is cut, by a browser, from HTML —
/// so it carries the title in the right language and looks like something rather than like an
/// ffmpeg filter.
/// </para>
/// </summary>
/// <param name="File">The picture.</param>
/// <param name="Ms">How long it stays up.</param>
/// <param name="FadeMs">
/// For the end slate: how long it takes to dissolve over the film's last frame, inside
/// <paramref name="Ms"/>; 0 cuts straight to it. The card at the head does not read it.
/// </param>
internal sealed record BumperOptions(string File, int Ms, int FadeMs = 0);
