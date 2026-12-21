namespace Cueline;

/// <summary>
/// Anything else a story wants said about itself, as a name and a value.
/// <para>
/// Cueline does not interpret these. They travel to the artifacts and out the other side, so that
/// whatever publishes the films — a help catalogue, a site, an index — can sort and group them
/// without Cueline having to know what a category or an audience is.
/// </para>
/// <para>
/// What it does do, once <c>"meta"</c> in <c>cueline.json</c> declares the names, is hold every story
/// to the declarations of its line — at build time, by the analyzer in Cueline (CUE001–CUE005) —
/// and fill in the declared defaults when the story is read. Undeclared, anything goes.
/// </para>
/// <para>
/// <b>Open on purpose.</b> The alternative was to grow properties on
/// <see cref="CuelineStoryAttribute"/> until it held somebody's taxonomy: a category, a
/// subcategory, an audience, an order within a larger story. Every one of those is real for the
/// product that needs it and noise for the next one, and none of them means anything to a tool that
/// makes films.
/// </para>
/// <example>
/// <code>
/// [CuelineStory(Order = 10)]
/// [CuelineMeta("category", "customers")]
/// [CuelineMeta("audience", "designer")]
/// [CuelineMeta("storyOrder", "20")]
/// public sealed class HowToAddACustomer : PlaywrightStoryTest { }
/// </code>
/// </example>
/// </summary>
/// <param name="name">What this is called. Repeating a name is a mistake and is reported as one.</param>
/// <param name="value">What it says. A string, because nothing here reads it.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class CuelineMetaAttribute(string name, string value) : Attribute
{
    /// <summary>What this is called.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(name)
        ? throw new ArgumentException("A metadata name cannot be empty.", nameof(name))
        : name.Trim();

    /// <summary>What it says.</summary>
    public string Value { get; } = value ?? throw new ArgumentNullException(nameof(value));
}
