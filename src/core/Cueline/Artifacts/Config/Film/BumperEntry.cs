namespace Cueline.Artifacts;

/// <summary>
/// The card at the head of a film: its title, in the language being cut.
/// <para>
/// Made as a picture before the film is, rather than shown inside the recording. A card recorded
/// with the run would carry whatever language that run was made in, which is right for a story
/// filmed once per language and wrong for one recording dubbed into several — every film but the
/// first would open with the wrong title.
/// </para>
/// </summary>
internal sealed record BumperEntry
{
    /// <summary>
    /// How long it stays up. Two and a half seconds is long enough to read a title and short
    /// enough not to be skipped past.
    /// </summary>
    public double Seconds { get; init; } = 2.5;

    /// <summary>
    /// A project's own HTML for the card, relative to the project, or <c>null</c> for the one
    /// Cueline ships. Anything with <c>{title}</c> in it works; it is an ordinary page, and the way
    /// to find out why yours looks wrong is to open it in a browser.
    /// </summary>
    public string? Page { get; init; }

    /// <summary>
    /// What a card Cueline composes shows, in order: any of <see cref="CardFields.All"/>. Left out,
    /// <see cref="CardFields.OpeningDefault"/> (the logo and the title) — once the project declares a
    /// <c>"brand"</c>; a project with neither keeps Cueline's default card. Not read when
    /// <see cref="Page"/> is given.
    /// </summary>
    public string[]? Show { get; init; }

    /// <summary>
    /// The card's <c>text</c> field, per language — a web address, a line under the title.
    /// <c>{title}</c> and <c>{slug}</c> are replaced in it. Left out, the field shows nothing.
    /// </summary>
    public Dictionary<string, string> Text { get; init; } = [];
}
