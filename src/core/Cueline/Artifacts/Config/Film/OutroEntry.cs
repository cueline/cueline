namespace Cueline.Artifacts;

/// <summary>
/// The slate at the end of a film: <c>"look": { "outro": { "text": { "en": "Made with Cueline" } } }</c>.
/// <para>
/// Made like the card at the head: a page of HTML photographed once per language, so it says its line
/// in the language being cut and names the story the film was made from.
/// </para>
/// </summary>
internal sealed record OutroEntry
{
    /// <summary>How long it stays up, in seconds; 0 for none.</summary>
    public double Seconds { get; init; } = 3;

    /// <summary>
    /// How long it takes to dissolve over the film's last frame, in milliseconds; 0 (the default) cuts
    /// straight to it. The dissolve is part of <see cref="Seconds"/>, so it does not make the film longer.
    /// </summary>
    public int FadeMs { get; init; }

    /// <summary>
    /// A project's own HTML for the slate, relative to the project, or <c>null</c> for the one Cueline
    /// ships. <c>{text}</c>, <c>{title}</c>, <c>{slug}</c> and <c>{language}</c> are replaced.
    /// </summary>
    public string? Page { get; init; }

    /// <summary>
    /// The line it says, per language. <c>{title}</c> and <c>{slug}</c> are replaced in it too. Left
    /// out, "Made with Cueline" — "Zrobione w Cueline" in Polish.
    /// </summary>
    public Dictionary<string, string> Text { get; init; } = [];

    /// <summary>
    /// What a slate Cueline composes shows, in order: any of <see cref="CardFields.All"/>. Left out,
    /// <see cref="CardFields.ClosingDefault"/> (the logo and the line) — once the project declares a
    /// <c>"brand"</c>; a project with neither keeps Cueline's default slate. Not read when
    /// <see cref="Page"/> is given.
    /// </summary>
    public string[]? Show { get; init; }
}
