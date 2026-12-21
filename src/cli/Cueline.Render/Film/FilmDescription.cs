using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>
/// What the film is about, in a sentence or two, written beside it as plain text so whoever publishes
/// the film (a video site, a landing page, a feed) can put it where it belongs, with the chapters and
/// anything else of their own.
/// <para>
/// The story's own description for the language when it declares one, else the first paragraph of the
/// narration that is in the film. Nothing is added to it: no links, no hashtags, no chapters.
/// </para>
/// </summary>
internal static class FilmDescription
{
    /// <summary>What the file's name ends in, after <c>&lt;slug&gt;-&lt;language&gt;</c>.</summary>
    public const string Extension = FilmFile.Description;

    /// <summary>
    /// The description in one language, on one line: the declared one, else the first paragraph said in
    /// the film; <c>null</c> when the story declares none and says nothing in that language.
    /// </summary>
    /// <param name="steps">The story as the viewer reads it, its pronunciation tokens written out.</param>
    /// <param name="language">The film's language.</param>
    public static string? Text(StepsDocument steps, string language)
    {
        ArgumentNullException.ThrowIfNull(steps);

        if (steps.Descriptions?.GetValueOrDefault(language) is { } declared && Whitespace.Collapse(declared) is { Length: > 0 } written)
            return written;

        // The narration of the steps cut from the opening is never heard, so it does not describe the film.
        foreach (var step in steps.Steps.Where(s => s.N is { } n && n > steps.SkipUntilStep))
        {
            foreach (var cue in step.Lines?.GetValueOrDefault(language)?.Cues ?? [])
            {
                if (Whitespace.Collapse(cue) is { Length: > 0 } paragraph)
                    return paragraph;
            }
        }

        return null;
    }

    /// <summary>
    /// Writes the file — the text and one line break, UTF-8 without a byte order mark — and returns where
    /// it landed, or <c>null</c> when there is nothing to write.
    /// </summary>
    public static string? Write(StepsDocument steps, string language, string outputPath)
        => Text(steps, language) is { } text ? TextFile.Write(outputPath, text + "\n") : null;
}
