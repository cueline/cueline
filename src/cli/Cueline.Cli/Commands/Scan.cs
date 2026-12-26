using Cueline.Artifacts;
using Cueline.Render;
using Cueline.Render.Scan;

namespace Cueline.Cli.Commands;

/// <summary>
/// <c>cueline scan &lt;film.mp4 | slug&gt; [--lang &lt;code&gt;]</c>: reads a finished film for secrets
/// before it is published — an e-mail address, a token, a password, a card number left on screen.
/// <para>
/// The second line of defence, after the frame guard and redaction: it reads what the viewer will
/// see, with Windows' OCR, and reports each thing with the moment it showed and only the first and
/// last two characters of it. Where there is no OCR, it says so and is not a failure.
/// </para>
/// </summary>
internal static class Scan
{
    /// <summary>What the project's <c>"encoding.secretScan.mode"</c> may be.</summary>
    public const string Off = "off", Warn = "warn", Fail = "fail";

    /// <summary>
    /// Scans the film named, or every language's film of the story <paramref name="target"/> names.
    /// Exits 1 when something was found, so a publishing script can stop on it.
    /// </summary>
    public static async Task<int> RunAsync(string target, Language? language, TextWriter? output = null, Func<string?, (ITextReader? Reader, string? Why)>? readers = null)
    {
        ArgumentNullException.ThrowIfNull(target);

        output ??= Console.Out;
        readers ??= OnThisMachine;

        var from = Directory.GetCurrentDirectory();
        var root = ProjectRoot.Find(from) ?? from;
        var project = ProjectConfig.Load(root);
        var films = Films(target, language, root, project);
        var found = 0;

        foreach (var (film, spoken) in films)
        {
            var (reader, why) = readers(spoken);

            if (reader is null)
            {
                output.WriteLine($"scan       {why}");

                return 0;
            }

            var report = await new SecretScan(reader, project.Encoding.SecretScan.Allow)
                .ScanAsync(film, ProjectPaths.For(root, project).Temporary);

            foreach (var line in report.Lines())
                output.WriteLine(line);

            found += report.Findings.Count;
        }

        return found == 0 ? 0 : 1;
    }

    /// <summary>
    /// The films to scan: the file itself when <paramref name="target"/> is one, otherwise the story's
    /// film in each language the project ships — or in <paramref name="language"/> — that exists.
    /// </summary>
    internal static IReadOnlyList<(string Film, string? Language)> Films(string target, Language? language, string root, ProjectConfig project)
    {
        if (File.Exists(target))
            return [(Path.GetFullPath(target), language?.Value)];

        if (target.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
            throw new CuelineException($"There is no film at '{target}'.");

        // Wherever "paths.film" put it, under whatever number it was cut with. A name no story can
        // publish as has no film, and is told the same as a story that was never cut. The languages are
        // cueline.json's, canonical as it was read, or the canonical one --lang gave.
        var films = !StorySlug.TryParse(target, out var slug)
            ? []
            : (language is { } only ? [only] : project.Languages.Select(Language.Parse))
                .Select(l => (Film: StoryFilms.Film(root, project, slug, l)?.Film, Language: (string?)l.Value))
                .Where(f => f.Film is not null)
                .Select(f => (f.Film!, f.Language))
                .ToList();

        return films.Count > 0
            ? films
            : throw new CuelineException(
                $"'{target}' is neither a film nor a story with a finished film under {ProjectPaths.For(root, project).Films}. " +
                $"Render it first (cueline render <assembly> {target}), or name the .mp4.");
    }

    /// <summary>What reads text on this machine, for a film in <paramref name="language"/>.</summary>
    public static (ITextReader? Reader, string? Why) OnThisMachine(string? language)
    {
        var reader = TextReaders.ForThisMachine(language, out var why);

        return (reader, why);
    }

    /// <summary>
    /// The scan a project asked for after each render, read before anything is cut: a misspelt value
    /// found after a long encode wastes the encode.
    /// </summary>
    public static string Mode(string? asked)
    {
        var mode = string.IsNullOrWhiteSpace(asked) ? Warn : asked.Trim().ToLowerInvariant();

        return mode is Off or Warn or Fail
            ? mode
            : throw new RenderException(
                $"\"encoding.secretScan.mode\" is \"{asked}\" in cueline.json; it can be \"off\", \"warn\" or \"fail\".");
    }

    /// <summary>
    /// The scan after a render, as <c>"encoding.secretScan"</c> asks. <c>"warn"</c> prints the report
    /// and keeps the film; <c>"fail"</c> moves the film to <paramref name="setAside"/> — where it can
    /// be looked at, but not picked up as finished — and stops the render with the report.
    /// Where there is no OCR it says so and carries on, whatever the mode.
    /// </summary>
    internal static async Task AfterCutAsync(
        string mode, SecretScanEntry entry, string film, string setAside, string? language, string? temporary,
        TextWriter output, Func<string?, (ITextReader? Reader, string? Why)>? readers = null)
    {
        if (mode == Off)
            return;

        var (reader, why) = (readers ?? OnThisMachine)(language);

        if (reader is null)
        {
            output.WriteLine($"scan  {language,-5}  skipped — {why}");

            // Not a failure, but a pipeline set to "fail" must not take silence for a pass.
            if (mode == Fail)
                Console.Error.WriteLine($"WARNING: \"encoding.secretScan.mode\" is \"fail\", but the film was not scanned: {why}");

            return;
        }

        SecretReport report;

        try
        {
            report = await new SecretScan(reader, entry.Allow).ScanAsync(film, temporary);
        }
        catch (Exception ex) when (mode == Warn && ex is not OperationCanceledException)
        {
            // The film is cut and fine; a scan that could not run is no reason to lose its subtitles and guide.
            Console.Error.WriteLine($"WARNING: the film could not be scanned for secrets: {ex.Message}");

            return;
        }
        catch (RenderException ex)
        {
            // "fail" promises that no unread film is called finished.
            File.Move(film, setAside, overwrite: true);

            throw new RenderException(
                $"The film could not be scanned for secrets, so it was set aside as '{setAside}': {ex.Message}", ex);
        }

        if (report.Findings.Count == 0)
        {
            output.WriteLine($"scan  {language,-5}  {report.FramesRead} frame(s) read, nothing that looks like a secret");

            return;
        }

        var lines = string.Join(Environment.NewLine, report.Lines());

        if (mode == Warn)
        {
            Console.Error.WriteLine($"WARNING: the film may show secrets. Kept, because \"encoding.secretScan.mode\" is \"warn\".{Environment.NewLine}{lines}");

            return;
        }

        File.Move(film, setAside, overwrite: true);

        throw new RenderException(
            $"The film may show secrets, so it was set aside as '{setAside}' and there is no finished film." +
            $"{Environment.NewLine}{lines}{Environment.NewLine}" +
            "Hide them in the story (redaction), or — when one is shown on purpose — add it to \"encoding.secretScan.allow\" in cueline.json.");
    }

    /// <summary>
    /// The scan of what is published beside a film: <paramref name="texts"/> as they are written (the
    /// subtitles), and <paramref name="pictures"/> read with OCR (the guide's). Under <c>"warn"</c> it
    /// says what it saw and returns nothing; under <c>"fail"</c> it returns the files that showed
    /// something, with the report, for the caller to remove and stop.
    /// </summary>
    internal static async Task<(IReadOnlyList<string> Files, string Report)> BesideAsync(
        string mode, SecretScanEntry entry, IReadOnlyList<(string File, IReadOnlyList<string> Lines)> texts,
        IReadOnlyList<string> pictures, string? language, Func<string?, (ITextReader? Reader, string? Why)>? readers = null)
    {
        if (mode == Off)
            return ([], string.Empty);

        var shown = new List<string>();
        var lines = new List<string>();
        var reader = pictures.Count > 0 ? (readers ?? OnThisMachine)(language).Reader : null;
        var scan = new SecretScan(reader ?? NoText.Instance, entry.Allow);

        if (reader is null && pictures.Count > 0)
        {
            Console.Error.WriteLine(
                $"WARNING: {pictures.Count} picture(s) not scanned: no text recognition available ({pictures[0]}" +
                $"{(pictures.Count > 1 ? " and others" : string.Empty)})");
        }

        void Look(string file, IReadOnlyList<string> read)
        {
            var (findings, _) = scan.Find([(0, read)]);

            if (findings.Count == 0)
                return;

            shown.Add(file);
            lines.AddRange(findings.Select(f => $"{file}  visible {f.Kind}: {f.Masked}"));
        }

        foreach (var (file, read) in texts)
            Look(file, read);

        foreach (var picture in reader is null ? [] : pictures)
        {
            try
            {
                Look(picture, await reader!.ReadLinesAsync(picture, CancellationToken.None));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Console.Error.WriteLine($"WARNING: '{picture}' could not be scanned for secrets: {ex.Message}");

                // "fail" promises that nothing unread passes.
                if (mode == Fail)
                {
                    shown.Add(picture);
                    lines.Add($"{picture}  could not be scanned");
                }
            }
        }

        if (lines.Count == 0)
            return ([], string.Empty);

        var report = string.Join(Environment.NewLine, lines);

        if (mode == Warn)
        {
            Console.Error.WriteLine($"WARNING: files written beside the film may show secrets:{Environment.NewLine}{report}");

            return ([], string.Empty);
        }

        return (shown, report);
    }

    /// <summary>Stands in where no picture is read: texts need no OCR, so they are scanned on any system.</summary>
    private sealed class NoText : ITextReader
    {
        public static readonly NoText Instance = new();

        public string Name => "none";

        public Task<IReadOnlyList<string>> ReadLinesAsync(string path, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<string>>([]);
    }
}
