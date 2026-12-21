using Cueline.Artifacts;

namespace Cueline;

/// <summary>
/// What the film is about in one language, in a sentence or two, when it differs from the one
/// <see cref="CuelineStoryAttribute.Description"/> written for every language.
/// <para>
/// A film's description is, in this order: this attribute for the language, then
/// <see cref="CuelineStoryAttribute.Description"/>, then the first paragraph of its narration in that
/// language. The cut writes it beside the film as <c>&lt;film&gt;.description.txt</c> and into its
/// manifest; whoever publishes the film puts it where it belongs.
/// </para>
/// <example>
/// <code>
/// [CuelineStory(Description = "How to add a customer and find them again on the list.")]
/// [CuelineDescription("pl", "Jak dodać klienta i znaleźć go potem na liście.")]
/// public sealed class HowToAddACustomer : PlaywrightStoryTest { }
/// </code>
/// </example>
/// </summary>
/// <param name="language">The language the description is in, such as <c>"pl"</c>. One description per language.</param>
/// <param name="description">The description: plain text, a sentence or two.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class CuelineDescriptionAttribute(string language, string description) : Attribute
{
    /// <summary>The language the description is in, trimmed and in its canonical form, as every language tag is.</summary>
    public string Language { get; } = LanguageCode.NormalizeOrLower(language);

    /// <summary>The description.</summary>
    public string Description { get; } = string.IsNullOrWhiteSpace(description)
        ? throw new ArgumentException("A description cannot be empty.", nameof(description))
        : description.Trim();
}
