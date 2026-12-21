using System.Globalization;
using System.Text.Json.Nodes;

using Cueline.Artifacts;

namespace Cueline.Cli.Commands;

internal static partial class FilmIndex
{
    /// <summary>
    /// Every film's manifest in the folders films are cut into — the project's, each line's and each
    /// variant's — once each.
    /// </summary>
    private static List<(string Path, FilmManifest Manifest)> Manifests(string root, ProjectConfig config, ProjectPaths paths)
    {
        var folders = new List<string> { paths.Films };
        string?[] lines = [null, .. config.Lines.Keys];
        string?[] variants = [null, .. config.Variants.Keys];

        foreach (var line in lines)
        {
            foreach (var variant in variants)
            {
                if (line is null && variant is null)
                    continue;

                folders.Add(ProjectPaths.For(root, ProjectConfig.LoadFor(root, new ConfigScope(line, Variant: variant))).Films);
            }
        }

        var found = new SortedDictionary<string, FilmManifest>(StringComparer.OrdinalIgnoreCase);

        foreach (var folder in folders.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists))
        {
            foreach (var file in ManifestsIn(folder))
            {
                if (!found.ContainsKey(file) && FilmManifest.TryRead(file) is { } manifest)
                    found[file] = manifest;
            }
        }

        return [.. found.Select(f => (f.Key, f.Value))];
    }

    /// <summary>Folders a films folder may hold that never hold films: packages, history, builds.</summary>
    private static readonly HashSet<string> Skipped = new(["node_modules", ".git", "bin", "obj"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Every manifest below <paramref name="folder"/>, without going into <see cref="Skipped"/> folders
    /// or hidden ones: a films folder set to the project's root must not walk its packages and builds.
    /// </summary>
    internal static IEnumerable<string> ManifestsIn(string folder)
    {
        var pending = new Stack<string>([folder]);
        var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0 };

        while (pending.Count > 0)
        {
            var at = pending.Pop();

            foreach (var file in Directory.EnumerateFiles(at, "*" + FilmManifest.Suffix, options))
                yield return file;

            foreach (var inner in Directory.EnumerateDirectories(at, "*", options))
            {
                var name = Path.GetFileName(inner);

                if (Skipped.Contains(name) || name.StartsWith('.')
                    || new DirectoryInfo(inner).Attributes.HasFlag(FileAttributes.Hidden))
                    continue;

                pending.Push(inner);
            }
        }
    }

    /// <summary>A film's number as a place to sort by; a film without one comes after every numbered one.</summary>
    private static int Place(string? number)
        => int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var place) && place > 0 ? place : int.MaxValue;

    /// <summary>One tab's films: a story each, in the order they are watched, with each language's film and what was made with it.</summary>
    private static JsonArray Films(IReadOnlyList<(string Path, FilmManifest Manifest)> manifests, IndexShowEntry show, string page)
    {
        var films = new JsonArray();

        // By the number the films show, then by Order. The number is counted when the film is cut,
        // from the stories as they are then; the Order is the one the story had when it was recorded,
        // so a story moved in its line and only cut again would otherwise stand where it used to.
        var stories = manifests
            .GroupBy(m => m.Manifest.Slug, StringComparer.Ordinal)
            .OrderBy(g => g.Min(m => Place(m.Manifest.Number)))
            .ThenBy(g => g.Min(m => m.Manifest.Order > 0 ? m.Manifest.Order : int.MaxValue))
            .ThenBy(g => g.Key, StringComparer.Ordinal);

        foreach (var story in stories)
        {
            var languages = new JsonObject();

            foreach (var language in story.GroupBy(m => m.Manifest.Language, StringComparer.Ordinal))
            {
                var main = language.Where(m => m.Manifest.Variant is null).OrderByDescending(m => File.GetLastWriteTimeUtc(m.Path)).ToList();
                var cuts = language.Where(m => m.Manifest.Variant is not null)
                    .GroupBy(m => m.Manifest.Variant!, StringComparer.Ordinal)
                    .Select(g => g.OrderByDescending(m => File.GetLastWriteTimeUtc(m.Path)).First())
                    .OrderBy(m => m.Manifest.Variant, StringComparer.Ordinal)
                    .ToList();
                var (at, film) = main.Count > 0 ? main[0] : cuts[0];

                languages[language.Key] = Version(film, Path.GetDirectoryName(at)!, main.Count > 0, cuts, show, page);
            }

            var first = story.OrderBy(m => m.Manifest.Variant is null ? 0 : 1).First().Manifest;

            films.Add(new JsonObject
            {
                ["slug"] = story.Key,
                ["number"] = first.Number,
                ["order"] = first.Order,
                ["meta"] = Texts(first.Meta),
                ["languages"] = languages,
            });
        }

        return films;
    }

    /// <summary>One language's film of a story, as the page shows it: only what <paramref name="show"/> asks for, and only what is there.</summary>
    /// <summary>
    /// The day the film was made, for the card beside its length (the date of the
    /// recording tells which film the reader is looking at). A manifest written before Cueline said so falls
    /// back to the oldest of the files the cut made — the subtitles and chapters stay as the cut left
    /// them, while the film itself is rewritten by <c>cueline poster</c>.
    /// </summary>
    internal static DateTimeOffset? Made(FilmManifest film, string folder)
    {
        if (film.Made is { } made)
            return made;

        var times = new[] { film.Film, film.Chapters }
            .Concat(film.Subtitles ?? [])
            .OfType<string>()
            .Select(f => Path.Combine(folder, f))
            .Where(File.Exists)
            .Select(f => new DateTimeOffset(File.GetLastWriteTime(f)))
            .ToList();

        return times.Count == 0 ? null : times.Min();
    }

    private static JsonObject Version(
        FilmManifest film, string folder, bool isFilm, IReadOnlyList<(string Path, FilmManifest Manifest)> cuts, IndexShowEntry show, string page)
    {
        string? Link(string? file) => LinkTo(file, folder, page);

        return new JsonObject
        {
            ["language"] = film.Language,
            ["title"] = film.Title,
            ["durationMs"] = film.DurationMs,
            ["made"] = Made(film, folder)?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["film"] = isFilm ? Link(film.Film) : null,
            ["poster"] = show.Posters ? Link(film.Poster) : null,
            ["subtitles"] = show.Subtitles ? Links((film.Subtitles ?? []).Select(s => (Path.GetExtension(s).TrimStart('.').ToUpperInvariant(), Link(s)))) : [],
            ["variants"] = show.Variants
                ? Links(cuts.Select(c => (c.Manifest.Variant!, LinkTo(c.Manifest.Film, Path.GetDirectoryName(c.Path)!, page))))
                : [],
            ["formats"] = show.Formats ? Links((film.Formats ?? []).Select(f => (f.Name, Link(f.File)))) : [],
            ["guide"] = show.Frames ? Link(film.Guide) : null,
            ["folder"] = show.Folders ? FolderUrl(page, folder) : null,
            ["steps"] = StepsOf(film, show.Frames ? Link : _ => null),
        };
    }

    /// <summary>Each step of a film: its number, chapter, narration, start and — through <paramref name="frame"/> — its picture.</summary>
    private static JsonArray StepsOf(FilmManifest film, Func<string?, string?> frame)
        => [.. film.Steps.Select(step => (JsonNode)new JsonObject
        {
            ["n"] = step.N,
            ["chapter"] = step.Chapter,
            ["narration"] = new JsonArray([.. (step.Narration ?? []).Select(p => (JsonNode)JsonValue.Create(p))]),
            ["startMs"] = step.StartMs,
            ["frame"] = frame(step.Frame),
        })];

    /// <summary>The address of a file in <paramref name="folder"/>, from the page; <c>null</c> when there is none.</summary>
    private static string? LinkTo(string? file, string folder, string page)
        => file is not null && Exists(Path.Combine(folder, file)) ? Url(page, Path.Combine(folder, file)) : null;

    /// <summary>The links that lead somewhere, each with its name.</summary>
    private static JsonArray Links(IEnumerable<(string Name, string? Url)> links)
        => [.. links.Where(l => l.Url is not null).Select(l => (JsonNode)new JsonObject { ["name"] = l.Name, ["url"] = l.Url })];

    /// <summary>The project's own files a tab lists: each folder <c>"index.extra"</c> names, with the files it asks for.</summary>
    private static JsonArray Extra(IReadOnlyList<IndexExtraEntry> extra, ProjectPaths paths, string page, string pagePath, List<string> warnings, bool folders = false)
    {
        var groups = new JsonArray();

        foreach (var entry in extra)
        {
            if (string.IsNullOrWhiteSpace(entry.Folder))
            {
                warnings.Add("an entry of \"index.extra\" in cueline.json names no \"folder\"; it is left out.");
                continue;
            }

            // "files": null passes JSON as no list at all; cueline doctor says so, and the page leaves the
            // folder out rather than fail on it.
            if (entry.Files is null)
            {
                warnings.Add($"\"index.extra\" has \"files\": null for the folder '{entry.Folder}'; it is left out. " +
                             "Leave \"files\" out for every file, or list them.");
                continue;
            }

            var folder = paths.Resolve(entry.Folder);

            if (!Directory.Exists(folder))
            {
                warnings.Add($"\"index.extra\" names the folder '{folder}', which is not there; it is left out.");
                continue;
            }

            var patterns = entry.Files.Where(f => !string.IsNullOrWhiteSpace(f)).DefaultIfEmpty("*").ToList();

            if (patterns.Select(p => IndexExtraEntry.FilesProblem(p)).FirstOrDefault(p => p is not null) is { } bad)
            {
                warnings.Add($"{bad} The folder '{folder}' is left out.");
                continue;
            }
            var files = patterns
                .SelectMany(p => Directory.EnumerateFiles(folder, p, SearchOption.TopDirectoryOnly))
                .Select(Path.GetFullPath)
                .Where(f => !string.Equals(f, pagePath, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase);

            groups.Add(new JsonObject
            {
                ["title"] = Texts(entry.Title),
                ["folder"] = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
                ["open"] = folders ? FolderUrl(page, folder) : null,
                ["files"] = new JsonArray([.. files.Select(f => (JsonNode)new JsonObject
                {
                    ["name"] = Path.GetFileName(f),
                    ["url"] = Url(page, f),
                })]),
            });
        }

        return groups;
    }

    /// <summary>A link to a folder, from the page: the folder's own address, ending in a slash so a browser lists it.</summary>
    private static string FolderUrl(string page, string folder)
    {
        var url = Url(page, Path.TrimEndingDirectorySeparator(folder));

        return url.EndsWith('/') ? url : url + "/";
    }

    private static JsonObject Show(IndexShowEntry show) => new()
    {
        ["folders"] = show.Folders,
        ["films"] = show.Films,
        ["variants"] = show.Variants,
        ["formats"] = show.Formats,
        ["subtitles"] = show.Subtitles,
        ["frames"] = show.Frames,
        ["posters"] = show.Posters,
    };

    /// <summary>
    /// A link from the page to a file: relative, with <c>/</c> and every part escaped, so the folder
    /// can be moved, copied or zipped with the page; a <c>file:</c> address only for a file on another drive.
    /// </summary>
    internal static string Url(string from, string file)
    {
        var relative = Path.GetRelativePath(from, file);

        if (Path.IsPathRooted(relative))
            return new Uri(relative).AbsoluteUri;

        return string.Join('/', relative
            .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Select(part => part == ".." ? part : Uri.EscapeDataString(part)));
    }

    private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);
}
