using Cueline.Artifacts;

namespace Cueline.Analyzers;

/// <summary>
/// What the analyzer needs of <c>cueline.json</c>: the lines, which one is the default, the
/// <c>"meta"</c> declarations for each, and whether stories are numbered.
/// </summary>
internal sealed class ProjectFile
{
    private readonly Dictionary<string, object?> _file;

    private readonly Dictionary<string, Dictionary<string, object?>> _lines = new(StringComparer.Ordinal);

    private ProjectFile(string path, Dictionary<string, object?> file)
    {
        Path = path;
        _file = file;

        if (LenientJson.Get(file, "lines") is Dictionary<string, object?> section)
        {
            foreach (var entry in section)
            {
                if (entry.Value is Dictionary<string, object?> line)
                    _lines[entry.Key] = line;
            }
        }

        var marked = _lines.Where(l => LenientJson.Get(l.Value, "default") is true).Select(l => l.Key).ToList();

        DefaultLine = marked.Count == 1 ? marked[0] : null;
        Numbered = _lines.Count > 0 || NumbersFilms(file) || _lines.Values.Any(NumbersFilms);
    }

    /// <summary>Where the file is.</summary>
    public string Path { get; }

    /// <summary>The names of the lines, as the file writes them.</summary>
    public IReadOnlyCollection<string> Lines => _lines.Keys;

    /// <summary>The line marked <c>"default": true</c>, or <c>null</c> when none is (or more than one is).</summary>
    public string? DefaultLine { get; }

    /// <summary>
    /// Whether a story's <c>Order</c> numbers its film — the project has lines, or a <c>paths.film</c>
    /// with <c>{number}</c> — so two stories with one <c>Order</c> in a line are a mistake.
    /// </summary>
    public bool Numbered { get; }

    /// <summary>Reads the file; <c>null</c> when it is not JSON — the command line says why.</summary>
    public static ProjectFile? Read(string path, string text)
        => LenientJson.TryParse(text, out var parsed, out _) && parsed is Dictionary<string, object?> file
            ? new ProjectFile(path, file)
            : null;

    /// <summary>The line a story is in: the one it names when there is one, the default line when it names none.</summary>
    /// <param name="named">The line the story names, or <c>null</c>.</param>
    /// <param name="line">The line, or <c>null</c> for none.</param>
    /// <returns>Whether the line it names exists (always, when it names none).</returns>
    public bool Resolve(string? named, out string? line)
    {
        if (named is null || string.IsNullOrWhiteSpace(named))
        {
            line = DefaultLine;

            return true;
        }

        line = _lines.ContainsKey(named) ? named : null;

        return line is not null;
    }

    /// <summary>
    /// The declarations for a story of <paramref name="line"/>: the file's <c>"meta"</c>, with the
    /// line's laid over it field by field — as <c>MetaDeclarations.For</c> does on the command line.
    /// </summary>
    public IReadOnlyDictionary<string, MetaDeclaration> MetaFor(string? line)
    {
        var declared = new Dictionary<string, MetaDeclaration>(StringComparer.Ordinal);

        if (LenientJson.Get(_file, "meta") is Dictionary<string, object?> meta)
        {
            foreach (var entry in meta)
            {
                if (entry.Value is Dictionary<string, object?> fields)
                    declared[entry.Key] = Overlay(new MetaDeclaration(entry.Key), fields);
            }
        }

        if (line is null || !_lines.TryGetValue(line, out var overlay) || LenientJson.Get(overlay, "meta") is not Dictionary<string, object?> changes)
            return declared;

        foreach (var entry in changes)
        {
            var existing = declared.Keys.FirstOrDefault(k => string.Equals(k, entry.Key, StringComparison.OrdinalIgnoreCase));

            if (entry.Value is not Dictionary<string, object?> fields)
            {
                if (existing is not null)
                    declared.Remove(existing);

                continue;
            }

            declared[existing ?? entry.Key] = Overlay(existing is null ? new MetaDeclaration(entry.Key) : declared[existing], fields);
        }

        return declared;
    }

    private static MetaDeclaration Overlay(MetaDeclaration declaration, Dictionary<string, object?> fields)
        => declaration.With(
            required: LenientJson.Get(fields, "required") as bool?,
            type: LenientJson.Get(fields, "type") as string,
            setDefault: LenientJson.Has(fields, "default"),
            @default: LenientJson.Text(LenientJson.Get(fields, "default")),
            values: LenientJson.Get(fields, "values") is List<object?> values
                ? [.. values.Select(v => LenientJson.Text(v) ?? string.Empty)]
                : null);

    private static bool NumbersFilms(Dictionary<string, object?> settings)
        => LenientJson.Get(LenientJson.Get(settings, "paths"), "film") is string film
            && film.IndexOf("{number}", StringComparison.OrdinalIgnoreCase) >= 0;
}
