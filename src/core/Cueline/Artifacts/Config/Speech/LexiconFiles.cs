using System.Text.Json;

namespace Cueline.Artifacts;

/// <summary>
/// Reads the pronunciation dictionaries a project lists in <c>"lexiconFiles"</c> and merges them under
/// its own <c>"lexicon"</c>.
/// <para>
/// Why: the same product names are said the same way in every app one person makes, and copying them
/// into each <c>cueline.json</c> lets the copies drift apart. One shared file keeps them in one place,
/// while the project still wins — an app that needs a word said differently only writes that word.
/// </para>
/// </summary>
internal static class LexiconFiles
{
    /// <summary>
    /// The lexicon a project is rendered with: its files in list order, a later file overriding an
    /// earlier one per language and headword, then the project's own <c>"lexicon"</c> over all of them.
    /// <para>
    /// A later layer's headword replaces an earlier one written in any case — <c>zorbic</c> in
    /// <c>cueline.json</c> replaces <c>Zorbic</c> from a shared file — because the lexicon finds such a word
    /// in any case. An entry that matches case (<c>spell</c> or <c>matchCase</c>), on either side, claims
    /// only its own spelling, so it replaces and is replaced only by the same headword written the same way:
    /// a spelled <c>NIP</c> from a shared file stays beside <c>nip</c> said by the project. Within one layer
    /// headwords are compared ordinally, and the lexicon gives a word the one written exactly as the text.
    /// </para>
    /// </summary>
    /// <param name="config">The project's settings.</param>
    /// <param name="root">The project: the folder <c>cueline.json</c> is in, which relative paths start at.</param>
    /// <exception cref="ProjectConfigException">A listed file is missing, unreadable or not a lexicon.</exception>
    public static Dictionary<string, Dictionary<string, LexiconEntry>> Merge(ProjectConfig config, string root)
        => Layered(config, root).ToDictionary(
            l => l.Key,
            l => l.Value.ToDictionary(w => w.Key, w => w.Value.Entry, StringComparer.Ordinal),
            StringComparer.Ordinal);

    /// <summary>
    /// Where each headword of the merged lexicon comes from: per language and headword, the full path
    /// of the file that won, or <c>cueline.json</c> for the project's own <c>"lexicon"</c>.
    /// <para>
    /// Why: with a shared file under every project, a word said wrongly has to be fixed where it is
    /// written; <c>cueline lexicon show</c> names that place instead of leaving the person to guess.
    /// </para>
    /// </summary>
    /// <param name="config">The project's settings.</param>
    /// <param name="root">The project: the folder <c>cueline.json</c> is in.</param>
    /// <exception cref="ProjectConfigException">A listed file is missing, unreadable or not a lexicon.</exception>
    public static Dictionary<(string Language, string Word), string> Origins(ProjectConfig config, string root)
        => Layered(config, root)
            .SelectMany(l => l.Value.Select(w => KeyValuePair.Create((l.Key, w.Key), w.Value.Source)))
            .ToDictionary();

    /// <summary>The merged lexicon, each headword with the entry that won and where it is written.</summary>
    private static Dictionary<string, Dictionary<string, (LexiconEntry Entry, string Source)>> Layered(ProjectConfig config, string root)
    {
        ArgumentNullException.ThrowIfNull(config);

        var merged = new Dictionary<string, Dictionary<string, (LexiconEntry Entry, string Source)>>(StringComparer.Ordinal);

        foreach (var (source, words) in Layers(config, root))
            Lay(merged, words, source);

        return merged;
    }

    private static IEnumerable<(string Source, Dictionary<string, Dictionary<string, LexiconEntry>> Words)> Layers(
        ProjectConfig config, string root)
    {
        foreach (var written in config.LexiconFiles ?? [])
        {
            var full = Resolve(written, root);
            yield return (full, Read(written, full));
        }

        yield return (ProjectConfig.FileName, config.Lexicon ?? []);
    }

    /// <summary>
    /// The full path of a listed file: <c>~/</c> or <c>~\</c> is the user's profile folder, environment
    /// variables are expanded, and a relative path starts at the project, never at the current directory.
    /// </summary>
    public static string Resolve(string written, string root)
    {
        var path = Environment.ExpandEnvironmentVariables(written.Trim());

        if (path is "~" || path.StartsWith("~/", StringComparison.Ordinal) || path.StartsWith("~\\", StringComparison.Ordinal))
            path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), path[1..].TrimStart('/', '\\'));

        return Path.GetFullPath(path, Path.GetFullPath(root));
    }

    private static Dictionary<string, Dictionary<string, LexiconEntry>> Read(string written, string full)
    {
        if (string.IsNullOrWhiteSpace(written))
            throw new ProjectConfigException("\"lexiconFiles\" lists an empty path.");

        try
        {
            using var document = JsonDocument.Parse(
                File.ReadAllText(full),
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new JsonException("the file is not an object of languages.");

            var languages = new Dictionary<string, Dictionary<string, LexiconEntry>>(StringComparer.Ordinal);

            foreach (var language in document.RootElement.EnumerateObject())
            {
                if (language.Name.StartsWith('$'))
                    continue;

                languages[language.Name] = language.Value.Deserialize<Dictionary<string, LexiconEntry>>(ProjectConfig.Reading) ?? [];
            }

            ConfigLanguages.Keys(languages, $"lexiconFiles: {written}");

            return languages;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            throw new ProjectConfigException(
                $"\"lexiconFiles\" lists '{written}' (full path '{full}'), which cannot be read as a lexicon: {ex.Message}", ex);
        }
    }

    private static void Lay(
        Dictionary<string, Dictionary<string, (LexiconEntry Entry, string Source)>> onto,
        Dictionary<string, Dictionary<string, LexiconEntry>> over,
        string source)
    {
        foreach (var (language, words) in over)
        {
            if (!onto.TryGetValue(language, out var target))
                onto[language] = target = new Dictionary<string, (LexiconEntry Entry, string Source)>(StringComparer.Ordinal);

            var layer = words ?? [];

            // A word this layer finds in any case hides an earlier one written in another case, unless that
            // one matches case; the same spelling is simply overwritten below.
            var anyCase = layer.Where(w => w.Value?.MatchesCase != true).Select(w => w.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var hidden = target.Where(t => t.Value.Entry?.MatchesCase != true && anyCase.Contains(t.Key)).Select(t => t.Key).ToList();

            foreach (var word in hidden)
                target.Remove(word);

            foreach (var (word, entry) in layer)
                target[word] = (entry, source);
        }
    }
}
