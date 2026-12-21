using System.Text;

namespace Cueline.Artifacts;

/// <summary>
/// What a finished film is called and where it goes, from <c>"paths.film"</c>: a pattern relative to
/// the films folder whose last part is the film's name — <c>{slug}/{lang}/{slug}-{lang}</c> unless a
/// project says otherwise.
/// <para>
/// <c>{slug}</c>, <c>{lang}</c> and <c>{number}</c> are replaced. A story with no number leaves
/// <c>{number}</c> out together with the separator after it (or, at the end of a part, before it):
/// <c>{number}-{slug}</c> is <c>01-intro</c> for a numbered story and <c>intro</c> for one without.
/// The number is the story's place in its line (see <see cref="StoryNumbering"/>).
/// </para>
/// <para>
/// A pattern has to name both <c>{slug}</c> and <c>{lang}</c>, or two films would be written to one
/// file. When its folders name both too, every film has a folder of its own, emptied before the film
/// is cut into it, and its guide is called <c>guide.md</c>. Otherwise several films
/// share a folder — <c>{number}-{slug}-{lang}</c> puts a whole line in one — and only the film's own
/// files are taken away, each of them named after it (see <see cref="GuideFiles"/>).
/// </para>
/// </summary>
internal static partial class FilmFiles
{
    /// <summary>The pattern when <c>"paths.film"</c> is left out: <c>{slug}/{lang}/{slug}-{lang}</c>.</summary>
    public const string DefaultPattern = "{slug}/{lang}/{slug}-{lang}";

    private const string Number = "{number}";

    private static readonly string[] Placeholders = ["{slug}", "{lang}", Number];

    private const string Separators = "-_. ";

    /// <summary>Where one film goes.</summary>
    /// <param name="paths">The project's folders: the films go below <see cref="ProjectPaths.Films"/>.</param>
    /// <param name="pattern">The pattern, or <c>null</c> for <see cref="DefaultPattern"/>.</param>
    /// <param name="slug">The story.</param>
    /// <param name="language">The language of the film.</param>
    /// <param name="number">The story's number in its line (see <see cref="StoryNumbering"/>), or <c>null</c> or empty for none.</param>
    /// <exception cref="ProjectConfigException">The pattern is not one films can be named by.</exception>
    public static FilmFile For(ProjectPaths paths, string? pattern, StorySlug slug, Language language, string? number)
    {
        ArgumentNullException.ThrowIfNull(paths);

        pattern ??= DefaultPattern;
        Check(pattern);

        var parts = Parts(pattern)
            .Select(part => Fill(part, slug, language, number ?? string.Empty))
            .ToList();

        if (parts.Any(p => p.Length == 0))
            throw new ProjectConfigException(
                $"\"paths.film\" is \"{pattern}\" in cueline.json, and for '{slug}' one of its parts is left empty. " +
                "Put something beside {number} in a part of its own.");

        var folder = Path.Combine([paths.Films, .. parts.Take(parts.Count - 1)]);

        return new FilmFile(Path.GetFullPath(folder), parts[^1]);
    }

    /// <summary>Whether a pattern names films by their number, so the cut has to count the stories of the line.</summary>
    public static bool Numbers(string? pattern)
        => pattern is not null && pattern.Contains(Number, StringComparison.Ordinal);

    /// <summary>
    /// Whether every film the pattern names has a folder of its own: its folders name both
    /// <c>{slug}</c> and <c>{lang}</c>. The default pattern does.
    /// </summary>
    public static bool OwnsFolder(string? pattern)
    {
        var folders = string.Join('/', Parts(pattern ?? DefaultPattern).SkipLast(1));

        return folders.Contains("{slug}", StringComparison.Ordinal) && folders.Contains("{lang}", StringComparison.Ordinal);
    }

    /// <summary>
    /// Where the guide's frames of one film go: <c>&lt;folder&gt;/frames/</c> for a film with a folder
    /// of its own, <c>&lt;folder&gt;/&lt;name&gt;.frames/</c> for one that shares it.
    /// </summary>
    /// <param name="film">The film, as <see cref="For"/> placed it.</param>
    /// <param name="pattern">The pattern it was placed by, or <c>null</c> for <see cref="DefaultPattern"/>.</param>
    public static string FramesFolder(FilmFile film, string? pattern)
    {
        ArgumentNullException.ThrowIfNull(film);

        return Path.Combine(film.Folder, GuideFor(pattern, film).Frames);
    }

    /// <summary>What the guide of <paramref name="film"/> is called, by the pattern that placed it.</summary>
    public static GuideFiles GuideFor(string? pattern, FilmFile film)
    {
        ArgumentNullException.ThrowIfNull(film);

        return OwnsFolder(pattern) ? GuideFiles.Default : GuideFiles.After(film.Name);
    }

    /// <summary>Whether a pattern can name films, said as the first thing wrong with it.</summary>
    /// <exception cref="ProjectConfigException">It cannot.</exception>
    public static void Check(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);

        string Problem(string what) =>
            $"\"paths.film\" is \"{pattern}\" in cueline.json, which {what}. Left out, it is \"{DefaultPattern}\".";

        if (string.IsNullOrWhiteSpace(pattern))
            throw new ProjectConfigException(Problem("is empty"));

        if (Path.IsPathRooted(pattern) || pattern.StartsWith('/') || pattern.StartsWith('\\'))
            throw new ProjectConfigException(Problem("is not relative to \"paths.films\""));

        var parts = pattern.Replace('\\', '/').Split('/');

        if (parts.Any(p => p.Trim() is "" or "." or ".."))
            throw new ProjectConfigException(Problem("has an empty part, \".\" or \"..\" in it"));

        if (!pattern.Contains("{slug}", StringComparison.Ordinal) || !pattern.Contains("{lang}", StringComparison.Ordinal))
            throw new ProjectConfigException(Problem("has to name both {slug} and {lang}, or two films would be written to one file"));

        var rest = Placeholders.Aggregate(pattern, (text, placeholder) => text.Replace(placeholder, string.Empty, StringComparison.Ordinal));

        if (rest.IndexOfAny(['{', '}']) >= 0)
            throw new ProjectConfigException(Problem("names something other than {slug}, {lang} and {number}"));

        if (rest.IndexOfAny(Path.GetInvalidFileNameChars().Where(c => c is not '/' and not '\\').ToArray()) >= 0)
            throw new ProjectConfigException(Problem("has a character a file name cannot have"));

        // A slug may end in digits — "intro-2" — so a number right after it cannot be told apart from
        // the slug: "intro-2-en" is story "intro-2", or story "intro" numbered 2. Before the slug it can.
        if (pattern.Contains("{slug}" + Number, StringComparison.Ordinal) || pattern.Contains("{slug}-" + Number, StringComparison.Ordinal))
            throw new ProjectConfigException(Problem(
                "puts {number} right after {slug}, where a slug that ends in digits (\"intro-2\") could not be told apart from " +
                "a number. Put the number before the slug, as in \"{number}-{slug}-{lang}\""));
    }

    /// <summary>The parts of a pattern, its folders first and the film's name last.</summary>
    private static string[] Parts(string pattern)
        => pattern.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

    private static string Fill(string part, StorySlug slug, Language language, string number)
    {
        if (number.Length == 0)
            part = WithoutNumber(part);

        return part
            .Replace("{slug}", slug, StringComparison.Ordinal)
            .Replace("{lang}", language, StringComparison.Ordinal)
            .Replace(Number, number, StringComparison.Ordinal);
    }

    /// <summary>A part with <c>{number}</c> taken out, with the one separator that would be left hanging.</summary>
    private static string WithoutNumber(string part)
    {
        var text = new StringBuilder(part);

        for (var at = part.LastIndexOf(Number, StringComparison.Ordinal); at >= 0;
             at = at == 0 ? -1 : part.LastIndexOf(Number, at - 1, StringComparison.Ordinal))
        {
            var end = at + Number.Length;

            if (end < text.Length && Separators.Contains(text[end], StringComparison.Ordinal))
                text.Remove(at, end - at + 1);
            else if (at > 0 && Separators.Contains(text[at - 1], StringComparison.Ordinal))
                text.Remove(at - 1, end - at + 1);
            else
                text.Remove(at, end - at);
        }

        return text.ToString();
    }
}
