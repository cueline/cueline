using System.Text;
using System.Text.RegularExpressions;

namespace Cueline.Artifacts;

internal static partial class FilmFiles
{
    /// <summary>
    /// Takes away whatever an earlier cut of this film left — the film, its subtitles, chapters,
    /// poster, versions for feeds, guide and pictures — so a new cut never keeps an old picture, and
    /// returns where the new one goes.
    /// <para>
    /// Only this film's files go. A film with a folder of its own loses the folder, as it always has;
    /// a film that shares one loses the files named after it, and its neighbours stay. The same film
    /// under any other number goes too — a story moved in its line is not left behind twice — and a
    /// folder only that old film was in goes with it. The films folder itself always stays.
    /// </para>
    /// <para>
    /// Cutting the film again never takes its <paramref name="variants"/>
    /// (<c>&lt;film&gt;-&lt;variant&gt;.*</c>, cut again only when asked for). The same film under an old
    /// number goes whole, its variants with it, in a shared folder as in one of its own: nothing would
    /// ever replace them, and the index would list them beside the new film with the old number.
    /// </para>
    /// </summary>
    /// <param name="paths">The project's folders: the films go below <see cref="ProjectPaths.Films"/>.</param>
    /// <param name="pattern">The pattern, or <c>null</c> for <see cref="DefaultPattern"/>.</param>
    /// <param name="slug">The story.</param>
    /// <param name="language">The language of the film.</param>
    /// <param name="number">The story's number in its line now, or <c>null</c> or empty for none.</param>
    /// <param name="variants">
    /// The variants declared in <c>cueline.json</c>: <c>&lt;film&gt;-&lt;variant&gt;.*</c> stay beside the
    /// film cut again, and go with the film under an old number.
    /// </param>
    /// <param name="others">
    /// Every other story of the project, when the caller has the list: a file or folder that is exactly
    /// what one of them would be called is never taken for this film's, whatever digits its name holds.
    /// </param>
    /// <exception cref="ProjectConfigException">The pattern is not one films can be named by.</exception>
    public static FilmFile Clear(
        ProjectPaths paths, string? pattern, StorySlug slug, Language language, string? number,
        IEnumerable<string>? variants = null, IEnumerable<string>? others = null)
    {
        var film = For(paths, pattern, slug, language, number);

        pattern ??= DefaultPattern;

        var owns = OwnsFolder(pattern);
        var last = Parts(pattern)[^1];
        var listed = others?.ToList();
        var declared = (variants ?? []).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => Regex.Escape("-" + v)).ToList();
        var named = Matcher(
            last, slug, language, (declared.Count == 0 ? string.Empty : $"(?<variant>{string.Join('|', declared)})?") + @"\..+");
        var neighbours = Neighbours(last, listed, slug, language);
        var kept = Kept(film.Name, variants);

        foreach (var folder in Folders(paths, pattern, slug, language, listed))
        {
            var current = string.Equals(folder, film.Folder, StringComparison.OrdinalIgnoreCase);

            if (owns && (!current || kept is null))
            {
                Directory.Delete(folder, recursive: true);
            }
            else if (owns)
            {
                KeepVariants(folder, kept!);
            }
            else
            {
                // A shared folder: the film's files under any number, and its variants' under an old
                // one — never a variant of the film being cut, nor a neighbour's file.
                foreach (var entry in Directory.EnumerateFileSystemEntries(folder)
                             .Where(e => IsFilmsOwn(named.Match(Path.GetFileName(e)), film.Name, neighbours))
                             .ToList())
                    Delete(entry);
            }

            if (!current)
                Prune(folder, paths.Films);
        }

        return film;
    }

    /// <summary>
    /// The film's own folder with its variants beside it: everything goes but their files, and the
    /// folder too when none of them is there.
    /// </summary>
    private static void KeepVariants(string folder, Regex kept)
    {
        foreach (var entry in Directory.EnumerateFileSystemEntries(folder)
                     .Where(e => Directory.Exists(e) || !kept.IsMatch(Path.GetFileName(e)))
                     .ToList())
            Delete(entry);

        if (!Directory.EnumerateFileSystemEntries(folder).Any())
            Directory.Delete(folder);
    }

    /// <summary>
    /// Whether a file in a shared folder is the film's to clear: named like it, not a variant of the
    /// film being cut, and not a neighbour's file.
    /// </summary>
    private static bool IsFilmsOwn(Match found, string film, Regex? neighbours)
    {
        if (!found.Success)
            return false;

        var name = found.Groups["name"].Value;
        var same = string.Equals(name, film, StringComparison.Ordinal);

        return !(found.Groups["variant"].Success && same) && (neighbours?.IsMatch(name) != true || same);
    }

    private static void Delete(string entry)
    {
        if (Directory.Exists(entry))
            Directory.Delete(entry, recursive: true);
        else
            File.Delete(entry);
    }

    /// <summary>The files of <paramref name="film"/>'s variants: <c>&lt;film&gt;-&lt;variant&gt;.*</c>; <c>null</c> for no variants.</summary>
    private static Regex? Kept(string film, IEnumerable<string>? variants)
    {
        var names = (variants ?? []).Where(v => !string.IsNullOrWhiteSpace(v)).Select(Regex.Escape).ToList();

        return names.Count == 0
            ? null
            : new Regex($@"^{Regex.Escape(film)}-({string.Join('|', names)})\..+$", RegexOptions.CultureInvariant);
    }

    /// <summary>
    /// What any of <paramref name="others"/> would be called by <paramref name="part"/>, with any number
    /// or none — never this story's; <c>null</c> when there are none to tell apart.
    /// </summary>
    private static Regex? Neighbours(string part, IEnumerable<string>? others, StorySlug slug, Language language)
    {
        // Only a number beside the slug can make one story's name look like another's.
        if (others is null || !part.Contains("{slug}", StringComparison.Ordinal) || !part.Contains(Number, StringComparison.Ordinal))
            return null;

        var names = others
            .Where(o => !string.IsNullOrWhiteSpace(o) && !string.Equals(o, slug, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .Select(o => Alternatives(part, o, language))
            .ToList();

        return names.Count == 0
            ? null
            : new Regex($"^({string.Join('|', names)})$", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture);
    }

    /// <summary>
    /// Where this film is now, under whatever number it was cut with — the most recently written
    /// first; empty when it was never cut. Found without counting the line, so a command that only
    /// reads a finished film needs no list of stories.
    /// </summary>
    /// <param name="paths">The project's folders.</param>
    /// <param name="pattern">The pattern, or <c>null</c> for <see cref="DefaultPattern"/>.</param>
    /// <param name="slug">The story.</param>
    /// <param name="language">The language of the film.</param>
    /// <param name="others">
    /// Every other story of the project, when the caller already has the list: what one of them would be
    /// called is never taken for this film. Nothing is listed to find them when they are left out.
    /// </param>
    /// <exception cref="ProjectConfigException">The pattern is not one films can be named by.</exception>
    public static IReadOnlyList<FilmFile> Existing(
        ProjectPaths paths, string? pattern, StorySlug slug, Language language, IEnumerable<string>? others = null)
    {
        ArgumentNullException.ThrowIfNull(paths);

        pattern ??= DefaultPattern;
        Check(pattern);

        var last = Parts(pattern)[^1];
        var listed = others?.ToList();
        var named = Matcher(last, slug, language, @"\..+");
        var neighbours = Neighbours(last, listed, slug, language);
        var found = new List<(FilmFile Film, DateTime Written)>();

        foreach (var folder in Folders(paths, pattern, slug, language, listed))
        {
            var entries = Directory.EnumerateFileSystemEntries(folder)
                .Select(e => (Entry: e, Match: named.Match(Path.GetFileName(e))))
                .Where(e => e.Match.Success && neighbours?.IsMatch(e.Match.Groups["name"].Value) != true)
                .ToList();

            foreach (var film in entries.GroupBy(e => e.Match.Groups["name"].Value, StringComparer.Ordinal))
                found.Add((new FilmFile(folder, film.Key), film.Max(e => Written(e.Entry))));

            // A folder of the film's own may hold nothing named after it — only the guide of a
            // frames-only render — and is the film's all the same.
            if (entries.Count == 0 && OwnsFolder(pattern) && Directory.EnumerateFileSystemEntries(folder).Any())
                found.Add((new FilmFile(folder, Fill(last, slug, language, string.Empty)), Written(folder)));
        }

        return [.. found.OrderByDescending(f => f.Written).Select(f => f.Film)];
    }

    /// <summary>The folders, there now, that this film was cut into under any number or none.</summary>
    private static List<string> Folders(ProjectPaths paths, string pattern, StorySlug slug, Language language, IReadOnlyList<string>? others)
    {
        var folders = new List<string> { Path.GetFullPath(paths.Films) };

        foreach (var part in Parts(pattern).SkipLast(1))
        {
            var match = Matcher(part, slug, language, string.Empty);
            var neighbours = Neighbours(part, others, slug, language);

            folders = [.. folders
                .Where(Directory.Exists)
                .SelectMany(Directory.EnumerateDirectories)
                .Where(d => match.IsMatch(Path.GetFileName(d)) && neighbours?.IsMatch(Path.GetFileName(d)) != true)];
        }

        return [.. folders.Where(Directory.Exists).Select(f => Path.GetFullPath(f))];
    }

    /// <summary>
    /// Matches one part of the pattern filled in for this film with any number, or with none, and
    /// then <paramref name="rest"/>. What the part filled in to is the group <c>name</c>.
    /// </summary>
    private static Regex Matcher(string part, StorySlug slug, Language language, string rest)
        => new(
            $"^(?<name>{Alternatives(part, slug, language)}){rest}$",
            RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture);

    /// <summary>
    /// One part filled in for a story, as an expression: with any number, or with none. Also filled in
    /// for the other stories of a line, whose slugs come as the caller listed them.
    /// </summary>
    private static string Alternatives(string part, string slug, string language)
    {
        string Expression(string text)
        {
            var written = new StringBuilder();

            foreach (var piece in Regex.Split(text, "({slug}|{lang}|{number})"))
            {
                written.Append(piece switch
                {
                    "{slug}" => Regex.Escape(slug),
                    // Any case: a film cut before languages were canonical is named "-pt-br", now "pt-BR".
                    "{lang}" => $"(?i:{Regex.Escape(language)})",
                    Number => @"\d+",
                    _ => Regex.Escape(piece),
                });
            }

            return written.ToString();
        }

        return $"{Expression(part)}|{Expression(WithoutNumber(part))}";
    }

    private static DateTime Written(string entry)
        => Directory.Exists(entry) ? Directory.GetLastWriteTimeUtc(entry) : File.GetLastWriteTimeUtc(entry);

    /// <summary>Takes away the folders a film left empty, up to the films folder, which stays.</summary>
    private static void Prune(string folder, string films)
    {
        var top = Path.GetFullPath(films).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        for (var at = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
             at.Length > top.Length;
             at = Path.GetDirectoryName(at)!)
        {
            // A folder already taken away is passed over; one that still holds something stops it.
            if (!Directory.Exists(at))
                continue;

            if (Directory.EnumerateFileSystemEntries(at).Any())
                return;

            Directory.Delete(at);
        }
    }
}
