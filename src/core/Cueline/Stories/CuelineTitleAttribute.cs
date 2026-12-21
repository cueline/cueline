using Cueline.Artifacts;

namespace Cueline;

/// <summary>
/// The film's title in one language, when it is neither the story's first chapter nor the one
/// <see cref="CuelineStoryAttribute.Title"/> written for every language.
/// <para>
/// A film's title is, in this order: this attribute for the language, then
/// <see cref="CuelineStoryAttribute.Title"/>, then the first chapter the story opens in that language,
/// then the slug. A declared title always wins over a chapter: the chapter names the first part of
/// the film, the title names the whole of it — the title card, <c>cueline describe</c>, the film's
/// manifest and the index all show it. Chapters themselves stay what they are.
/// </para>
/// <example>
/// <code>
/// [CuelineStory(Title = "How to add a customer")]
/// [CuelineTitle("pl", "Jak dodać klienta")]
/// public sealed class HowToAddACustomer : PlaywrightStoryTest { }
/// </code>
/// </example>
/// </summary>
/// <param name="language">The language the title is in, such as <c>"pl"</c>. One title per language.</param>
/// <param name="title">The title.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class CuelineTitleAttribute(string language, string title) : Attribute
{
    /// <summary>The language the title is in, trimmed and in its canonical form, as every language tag is.</summary>
    public string Language { get; } = LanguageCode.NormalizeOrLower(language);

    /// <summary>The title.</summary>
    public string Title { get; } = string.IsNullOrWhiteSpace(title)
        ? throw new ArgumentException("A title cannot be empty.", nameof(title))
        : title.Trim();
}
