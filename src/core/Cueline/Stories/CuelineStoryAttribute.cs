namespace Cueline;

/// <summary>
/// Says the things about a story that cannot be worked out from the story itself. A typical story
/// carries no attribute at all: its identifier comes from the class name and its title from the
/// first chapter, so there is nothing left to declare.
/// <para>
/// Reach for this only when something has to differ from the convention. Every property here is
/// independent — setting one does not oblige you to set the rest.
/// </para>
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class CuelineStoryAttribute : Attribute
{
    /// <summary>
    /// Identifier to publish under, replacing the one derived from the class name. Worth setting
    /// for a story whose class you expect to rename, since the identifier is a path other people's
    /// links point at.
    /// </summary>
    public string? Slug { get; init; }

    /// <summary>
    /// The film's title in every language, for the case where the film's name and its opening
    /// chapter genuinely differ. Left out, the title is the story's first <see cref="Step.Chapter"/>
    /// in each language, which is already written and already translated.
    /// <para>
    /// Declared, it wins over the chapter — on the title card, in <c>cueline describe</c>, the film's
    /// manifest and the index — and <see cref="CuelineTitleAttribute"/> wins over it for one language.
    /// </para>
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    /// What the film is about, in a sentence or two, in every language — plain text, no links or
    /// hashtags. Left out, it is the first paragraph of the narration in each language.
    /// <para>
    /// The cut writes it beside the film as <c>&lt;film&gt;.description.txt</c> and into the film's
    /// manifest, for whoever publishes the film; <see cref="CuelineDescriptionAttribute"/> wins over it
    /// for one language.
    /// </para>
    /// </summary>
    public string? Description { get; init; }

    /// <summary>Position among sibling stories in a catalog. Untouched stories sort by slug.</summary>
    public int Order { get; init; }

    /// <summary>
    /// Whether the picture itself differs between languages, and so has to be recorded once for
    /// each of them.
    /// <para>
    /// Left alone, one recording serves every language: the screen is the same and only the voice
    /// over it changes, which is both cheaper and what most applications actually look like. Set it
    /// when the interface is translated — different words on the buttons, different addresses,
    /// a different shape to the page — because then a single recording could only ever be right for
    /// one of them.
    /// </para>
    /// <para>
    /// A story that sets this is told which language it is recording, so it can open the right
    /// address or switch the interface before the first step.
    /// </para>
    /// </summary>
    public bool PerLanguage { get; init; }

    /// <summary>
    /// Cut everything up to and including this step out of the finished film. The steps still run —
    /// there is nothing to record without signing in first — but the viewer joins at the screen
    /// where the instruction actually begins, and the whole timeline shifts back with them.
    /// <para>
    /// Zero, the default, cuts nothing. Cueline does not assume your first step is a login;
    /// a story that opens on something worth watching should not have to opt out of being trimmed.
    /// </para>
    /// </summary>
    public int SkipUntilStep { get; init; }

    /// <summary>
    /// The release this story is new in — <c>"2.4"</c> — or <c>null</c>. Every story marked with one
    /// release is joined into that release's "What's new" film by <c>cueline whats-new</c>, behind
    /// a slate listing them, so the release notes get a film without anybody editing one.
    /// <para>
    /// For a story that is old with one new chapter in it, mark the chapter instead, with
    /// <see cref="Step.Since"/>.
    /// </para>
    /// </summary>
    public string? Since { get; init; }

    /// <summary>
    /// The line of films this story is in — a name from <c>"lines"</c> in <c>cueline.json</c> — or
    /// <c>null</c> for the line marked <c>"default": true</c> (and, in a project without lines, the
    /// file as it stands). The line's settings are laid over the file for this story's films, and
    /// its <c>{number}</c> is counted among the stories of that line.
    /// </summary>
    public string? Line { get; init; }
}
