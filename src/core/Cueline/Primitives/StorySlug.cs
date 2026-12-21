using System.Diagnostics.CodeAnalysis;

using Cueline.Artifacts;

namespace Cueline;

/// <summary>
/// What a story publishes as, checked against the one rule its films need: <c>how-to-add-a-customer</c>.
/// It names the story's work folder, its films and its guide, so a method that takes a slug and a
/// <see cref="Language"/> side by side cannot be handed the two the wrong way round.
/// <para>
/// A story keeps declaring its slug as a string (<c>[CuelineStory(Slug = ...)]</c>, <see cref="Slug"/>)
/// and so do the contract files; a string becomes a <see cref="StorySlug"/> once, where it is read.
/// That it is one folder's name is still checked where folders are made (<see cref="ProjectPaths"/>).
/// </para>
/// </summary>
internal readonly record struct StorySlug
{
    private readonly string? _value;

    private StorySlug(string slug) => _value = slug;

    /// <summary>
    /// The slug as the story wrote it.
    /// <para>
    /// <c>default(StorySlug)</c> holds no slug and throws here rather than giving an empty string:
    /// an empty slug would quietly name the films folder itself as a film's.
    /// </para>
    /// </summary>
    /// <exception cref="InvalidOperationException">This is <c>default(StorySlug)</c>.</exception>
    public string Value => _value ?? throw new InvalidOperationException("A story's slug was used before it was set.");

    /// <summary>The slug <paramref name="slug"/> is, refused when films cannot be named by it (see <see cref="Problem"/>).</summary>
    /// <exception cref="ArgumentException"><paramref name="slug"/> is empty.</exception>
    /// <exception cref="ProjectConfigException"><paramref name="slug"/> cannot name films; the message says why and what to write instead.</exception>
    public static StorySlug Parse(string slug)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);

        return Problem(slug) is { } problem ? throw new ProjectConfigException(problem) : new StorySlug(slug);
    }

    /// <summary>The slug <paramref name="slug"/> is; <c>false</c> when it is empty or cannot name films.</summary>
    public static bool TryParse([NotNullWhen(true)] string? slug, out StorySlug storySlug)
    {
        storySlug = !string.IsNullOrWhiteSpace(slug) && Problem(slug) is null ? new StorySlug(slug) : default;

        return storySlug._value is not null;
    }

    /// <summary>
    /// What is wrong with <paramref name="slug"/> as the name of a story's films, or <c>null</c> when
    /// nothing is. A slug with a <c>.</c> in it is refused: a film's files are told apart by what follows
    /// the first <c>.</c> after its name — <c>intro.vtt</c>, <c>intro.guide.md</c> — so <c>intro.v2.mp4</c>
    /// would be taken for a file of <c>intro</c>'s.
    /// </summary>
    public static string? Problem(string slug)
    {
        ArgumentNullException.ThrowIfNull(slug);

        return slug.Contains('.', StringComparison.Ordinal)
            ? $"The story \"{slug}\" has a '.' in its slug. A film's files are told apart by what follows the first '.' " +
              $"after its name (\"{slug}.vtt\" would read as a file of \"{slug[..slug.IndexOf('.', StringComparison.Ordinal)]}\"'s), " +
              $"so a slug cannot hold one. Name it \"{slug.Replace('.', '-')}\" instead, in [CuelineStory(Slug = ...)] or in what the tests list."
            : null;
    }

    /// <summary>Checks <paramref name="slug"/>, as <see cref="Parse"/> does.</summary>
    /// <exception cref="ArgumentException"><paramref name="slug"/> is empty.</exception>
    /// <exception cref="ProjectConfigException"><paramref name="slug"/> cannot name films.</exception>
    public static explicit operator StorySlug(string slug) => Parse(slug);

    /// <summary>The slug, for the strings paths, contract files and messages are made of.</summary>
    public static implicit operator string(StorySlug slug) => slug.Value;

    /// <summary>
    /// The slug; empty for <c>default(StorySlug)</c>, so a message or the debugger showing one does
    /// not throw while it is reporting something else.
    /// </summary>
    public override string ToString() => _value ?? string.Empty;
}
