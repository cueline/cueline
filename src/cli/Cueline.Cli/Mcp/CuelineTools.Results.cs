using System.Text.RegularExpressions;

using Cueline.Artifacts;
using Cueline.Render.Scan;

using ModelContextProtocol;

namespace Cueline.Cli.Mcp;

internal sealed partial class CuelineTools
{
    private static ProjectFile File(string path)
    {
        var text = System.IO.File.ReadAllText(path);

        return new ProjectFile(path, text.Length > FileLimit ? text[..FileLimit] : text);
    }

    internal static string Limited(string text) => text.Length > FileLimit ? text[..FileLimit] + "\n…" : text;

    private static string McpPath(string path) => McpProject.Shown(path);

    internal static CommandOutput Output(ChildResult run)
        => new(run.ExitCode, run.TimedOut, Limited(SecretDetectors.Hide(run.Output.TrimEnd())));

    internal static string Next(ChildResult run, IReadOnlyList<RenderFailure> failures, bool framesOnly)
    {
        if (run.Succeeded)
            return framesOnly
                ? "Read the guide (read_guide) and check every step. When the story is right, a person makes the film: render with framesOnly=false."
                : "The film is made. Leave the change for a person to review.";

        if (failures is [var failure, ..])
            return $"Step {(failure.Step is { } n ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) : "(off camera)")} failed. " +
                "Open the screenshot, fix the locator or page object at the source line, and render again.";

        return run.TimedOut
            ? "The render was stopped. Render with framesOnly, or raise timeoutSeconds."
            : "Read 'error' and 'output'. A missing tool (ffmpeg, browser, voice) is named by doctor.";
    }

    /// <summary>Writes the render's log where read_report finds it, and returns its path.</summary>
    internal static string Keep(string work, IReadOnlyList<string> arguments, ChildResult run)
    {
        Directory.CreateDirectory(work);

        var log = Path.Combine(work, ReportFileName);

        System.IO.File.WriteAllText(
            log,
            $"cueline {string.Join(' ', arguments)}\n" +
            $"exit code {run.ExitCode}{(run.TimedOut ? " (stopped: time limit)" : string.Empty)} · {run.Elapsed.TotalSeconds:0.0} s\n\n" +
            SecretDetectors.Hide(run.Output));

        return log;
    }

    /// <summary>Every folder a run of the story may report a failure in: the story's, and each language's.</summary>
    private static IEnumerable<string> RunFolders(string work)
        => Directory.Exists(work) ? [work, .. Directory.EnumerateDirectories(work).Order(StringComparer.Ordinal)] : [];

    internal static void ClearFailures(string work)
    {
        foreach (var folder in RunFolders(work))
            FailureFile.Clear(folder);
    }

    internal static IEnumerable<RenderFailure> Failures(string work)
    {
        foreach (var folder in RunFolders(work))
        {
            if (FailureFile.TryRead(folder) is { } failure)
                yield return RenderFailure.From(failure, folder);
        }
    }

    /// <summary>The guides of the story, in each language, saying which this run wrote.</summary>
    private IEnumerable<GuideWritten> Guides(StorySlug slug, DateTime since)
    {
        // The story's own languages: a story can say it is told in fewer, or other, than the project.
        var languages = StoryFilms.ConfigOf(Project.Root, Project.Config, Project.Paths, slug).Languages;

        foreach (var language in languages.Order(StringComparer.Ordinal))
        {
            // cueline.json's languages were made canonical as it was read.
            if (StoryFilms.Guide(Project.Root, Project.Config, slug, Cueline.Language.Parse(language)) is not { } found)
                continue;

            var page = Path.Combine(found.Film.Folder, found.Files.Page);

            yield return new GuideWritten(language, page, System.IO.File.GetLastWriteTimeUtc(page) >= since.AddSeconds(-1));
        }
    }

    /// <summary>
    /// The slug a tool was given: letters, digits, <c>-</c> and <c>_</c>, not starting with <c>-</c> — so
    /// none is let through that a story's films cannot be named by (<see cref="StorySlug"/>).
    /// <para>
    /// Why a list of what is allowed, not of what is not: the slug reaches a command line (a leading dash
    /// reads as an option), names a work folder (a separator leads elsewhere) and fills <c>{story}</c> in
    /// <c>"test.command"</c>, which a shell runs — where <c>&amp;</c>, <c>;</c>, <c>|</c>, <c>$( )</c>,
    /// <c>%VAR%</c>, a quote or a space would run something other than the story.
    /// </para>
    /// </summary>
    internal static StorySlug RequireSlug(string slug)
        => slug is not null && SlugPattern().IsMatch(slug)
            ? StorySlug.Parse(slug)
            : throw new McpException(
                $"'{slug}' is not a story's slug: a slug is letters, digits, '-' and '_', and does not start with '-'; " +
                "list_stories gives them.");

    /// <summary>The language a tool was given, in any spelling of a language code, in its canonical form.</summary>
    internal static Cueline.Language Language(string language)
        => Cueline.Language.TryParse(language, out var canonical)
            ? canonical
            : throw new McpException($"'{language}' is not a language tag, such as en or pt-br.");

    [GeneratedRegex(@"^[A-Za-z0-9_][A-Za-z0-9_-]*\z")]
    private static partial Regex SlugPattern();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._:-]{0,127}$")]
    private static partial Regex NamePattern();
}
