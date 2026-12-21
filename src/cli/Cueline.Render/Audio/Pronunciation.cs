using System.Text.RegularExpressions;

using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>
/// Replaces pronunciation tokens with what the narrator should actually say.
/// <para>
/// A product is written one way and said another. Written "Zorbic", a Polish narrator reads it as
/// English and produces something the viewer does not recognise as the application they are looking
/// at. So a story writes <c>[[app]]</c> and each language decides how that sounds — while the brand
/// stays itself in code, in logs and on screen.
/// </para>
/// <para>
/// <b>Inflection stays outside the brackets.</b> The token stands for the stem, so a Polish case
/// ending is simply written after it: <c>do [[app]]a</c> becomes <c>do Zorbika</c>. One value covers
/// every form and there is no table to keep.
/// </para>
/// <para>
/// <b>Spoken and written are two answers.</b> The narrator hears the language's own value, falling
/// back to <c>default</c> (<see cref="Expand"/>). The viewer reads <c>default</c>, falling back to
/// the token's own name (<see cref="Write(string)"/>) — subtitles, the written guide, chapter titles
/// and the title card all show the brand as it is spelled, never as it is said.
/// </para>
/// </summary>
internal sealed partial class Pronunciation
{
    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _entries;

    /// <summary>A pronunciation that leaves every text alone.</summary>
    public static Pronunciation None { get; } = new(new Dictionary<string, IReadOnlyDictionary<string, string>>());

    /// <inheritdoc cref="Pronunciation"/>
    public Pronunciation(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> entries)
        => _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    /// <summary>
    /// Expands every token in a text for one language, falling back to the entry's default.
    /// <para>
    /// A token nobody declared stops the run. The alternative is a narrator reading the brackets
    /// aloud, which is only discovered by listening to a finished film.
    /// </para>
    /// </summary>
    public string Expand(string text, Language language)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (!text.Contains("[[", StringComparison.Ordinal))
            return text;

        return Token().Replace(text, match =>
        {
            var name = match.Groups[1].Value;

            if (!_entries.TryGetValue(name, out var spoken))
                throw new RenderException(
                    $"Nothing says how to pronounce '[[{name}]]'. Add it to \"pronounce\" in the " +
                    "project configuration, or the narrator will read the brackets out loud.");

            if (spoken.TryGetValue(language, out var forLanguage))
                return forLanguage;

            if (spoken.TryGetValue(DefaultKey, out var fallback))
                return fallback;

            throw new RenderException(
                $"'[[{name}]]' has no pronunciation for '{language}' and no \"{DefaultKey}\" to fall back on.");
        });
    }

    /// <summary>
    /// Replaces every token in a text with what the viewer should read: the entry's default, or
    /// the token's own name when the entry has no default. <c>[[Zorbic]]</c> declared only as
    /// <c>{"pl": "Zorbik"}</c> therefore reads "Zorbic" on screen.
    /// <para>
    /// A token nobody declared reads as its bare name rather than stopping the run, unlike
    /// <see cref="Expand"/>. The narrator is the guard: in a full render it has already refused the
    /// same text before anything reaches the screen. What is left is a film cut without narration —
    /// a guide-only project needs no speech engine and nothing to pronounce — and there the name in
    /// the brackets is the best spelling anybody wrote down. Brackets on screen are the one result
    /// that is never right.
    /// </para>
    /// </summary>
    public string Write(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (!text.Contains("[[", StringComparison.Ordinal))
            return text;

        // Then what a cue asks of the narrator — [[pause:300]], [[em:zapisz]] — which the viewer
        // reads as the words it wraps, or not at all. Tokens first, so [[em:[[app]]]] reads the brand.
        return Spoken.Directives.Write(WriteTokens(text));
    }

    /// <summary>
    /// The text with its pronunciation tokens written out as the viewer reads them, and its other
    /// brackets left in place — what <see cref="Spoken.Directives.Anchors"/> counts words in.
    /// </summary>
    internal string WriteTokens(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (!text.Contains("[[", StringComparison.Ordinal))
            return text;

        return Token().Replace(text, match =>
        {
            var name = match.Groups[1].Value;

            return _entries.TryGetValue(name, out var entry) && entry.TryGetValue(DefaultKey, out var written)
                ? written
                : name;
        });
    }

    /// <summary>
    /// The story as the viewer reads it: every title, description, chapter and cue with its tokens written out.
    /// <para>
    /// Done once, on the whole document, so everything cut from it — the plan's subtitles, the
    /// chapters inside the film, the guide page, the title card — reads the same and none of them
    /// needs to know pronunciation exists. The narration is not made from this: it expands the raw
    /// text per language, and the speech cache is keyed on that.
    /// </para>
    /// </summary>
    public StepsDocument Write(StepsDocument steps)
    {
        ArgumentNullException.ThrowIfNull(steps);

        return steps with
        {
            Titles = steps.Titles.ToDictionary(t => t.Key, t => Write(t.Value), StringComparer.Ordinal),
            Descriptions = steps.Descriptions?.ToDictionary(d => d.Key, d => Write(d.Value), StringComparer.Ordinal),
            Steps = [.. steps.Steps.Select(step => step.Lines is null ? step : step with
            {
                Lines = step.Lines.ToDictionary(
                    l => l.Key,
                    l => new LineEntry(
                        l.Value.Chapter is null ? null : Write(l.Value.Chapter),
                        l.Value.Cues is null ? null : [.. l.Value.Cues.Select(Write)]),
                    StringComparer.Ordinal),
            })],
        };
    }

    private const string DefaultKey = "default";

    [GeneratedRegex(@"\[\[([a-zA-Z0-9_-]+)\]\]")]
    private static partial Regex Token();
}
