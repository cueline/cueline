namespace Cueline.Artifacts;

/// <summary>
/// What one finished film is, written beside it by the cut as <c>&lt;film&gt;.film.json</c>: the story it
/// tells, in which language and line, the files made with it, and where each step starts in the
/// finished film — the opening video and title card counted.
/// <para>
/// What the index of films is made from (<c>cueline index</c>), so that page never needs the test
/// assembly or the stories' code: everything it lists and searches is here, on disk, beside the film.
/// Its name begins with the film's, so whatever clears the film clears it too.
/// </para>
/// <para>
/// Every file is named relative to the folder this file is in.
/// </para>
/// </summary>
/// <param name="Cueline">The shape of this file: <see cref="Format"/>.</param>
/// <param name="Slug">The story.</param>
/// <param name="Language">The film's language.</param>
/// <param name="Line">The line the story is in, or absent for none.</param>
/// <param name="Number">The story's number in its line, or absent for none.</param>
/// <param name="Order">The story's <c>Order</c>.</param>
/// <param name="Variant">The variant this is a cut of, or absent for the film itself.</param>
/// <param name="Title">What the story is called in this language, or absent.</param>
/// <param name="Description">What the film is about, in a sentence or two, or absent when the story says nothing in this language.</param>
/// <param name="Meta">What the story says about itself with <c>[CuelineMeta]</c>, or absent.</param>
/// <param name="DurationMs">How long the film is.</param>
/// <param name="Film">The film: <c>&lt;film&gt;.mp4</c>.</param>
/// <param name="Subtitles">Its subtitles, WebVTT first, or absent for none.</param>
/// <param name="Chapters">Its chapters as lines for a video description, or absent for none.</param>
/// <param name="DescriptionFile">Its description as plain text, <c>&lt;film&gt;.description.txt</c>, or absent for none.</param>
/// <param name="Poster">Its poster, or absent for none.</param>
/// <param name="Formats">The versions for feeds made from it, or absent for none.</param>
/// <param name="Guide">Its written guide — the HTML page when there is one, the Markdown page otherwise — or absent.</param>
/// <param name="Frames">The folder of the guide's pictures, or absent.</param>
/// <param name="Steps">Every step that is in the film, in order.</param>
/// <param name="Made">When the film was cut, or absent in a manifest written before Cueline said so.</param>
internal sealed record FilmManifest(
    string Cueline,
    string Slug,
    string Language,
    string? Line,
    string? Number,
    int Order,
    string? Variant,
    string? Title,
    string? Description,
    IReadOnlyDictionary<string, string>? Meta,
    int DurationMs,
    string Film,
    IReadOnlyList<string>? Subtitles,
    string? Chapters,
    string? DescriptionFile,
    string? Poster,
    IReadOnlyList<FilmManifestFormat>? Formats,
    string? Guide,
    string? Frames,
    IReadOnlyList<FilmManifestStep> Steps,
    DateTimeOffset? Made = null)
{
    /// <summary>What <see cref="Cueline"/> says: a film's manifest, in the first shape there is.</summary>
    public const string Format = "film/1";

    /// <summary>What a manifest's name ends with: <c>&lt;film&gt;.film.json</c>.</summary>
    public const string Suffix = ".film.json";

    /// <summary>The manifest of the film <paramref name="filmName"/>: <c>&lt;filmName&gt;.film.json</c>.</summary>
    public static string FileFor(string filmName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filmName);

        return filmName + Suffix;
    }

    /// <summary>
    /// Reads a manifest, or <c>null</c> when the file is not one Cueline wrote in a shape it knows — a
    /// file of the project's own that happens to end the same way is passed over, not refused.
    /// </summary>
    public static FilmManifest? TryRead(string path)
    {
        try
        {
            var manifest = Json.Read<FilmManifest>(path);

            return manifest.Cueline == Format && !string.IsNullOrWhiteSpace(manifest.Slug)
                   && !string.IsNullOrWhiteSpace(manifest.Language) && !string.IsNullOrWhiteSpace(manifest.Film)
                ? manifest with { Steps = manifest.Steps ?? [] }
                : null;
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or IOException or InvalidOperationException
                                       or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }
}
