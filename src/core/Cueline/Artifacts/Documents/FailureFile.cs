using System.Text.RegularExpressions;

namespace Cueline.Artifacts;

/// <summary>
/// Reads and writes where a run stopped. See <see cref="FailureDocument"/>.
/// <para>
/// Which step failed is known only inside <see cref="Playback"/>, and the exception it throws is the
/// project's own — a Playwright timeout, an assertion — which must reach the test framework exactly
/// as it was thrown. So the step is written onto the exception's <see cref="Exception.Data"/> on its
/// way past (by an exception filter, which leaves the stack where it was), and read back here by
/// whoever catches it at the top of the run.
/// </para>
/// </summary>
internal static partial class FailureFile
{
    /// <summary>Name this file always has, in the run's own folder.</summary>
    public const string FileName = FailureDocument.FileName;

    /// <summary>Name of the picture of the page, beside this file.</summary>
    public const string ScreenshotFileName = FailureDocument.ScreenshotFileName;

    /// <summary>The longest message kept: Playwright's call log can run to pages, and the top says what matters.</summary>
    internal const int MessageLimit = 4000;

    private const string StepKey = "Cueline.FailedStep";

    /// <summary>
    /// WebDriver's names for the ways of finding an element, as the <c>By</c> that asks for each is
    /// written. An id, a name and a class are sent as CSS by the W3C protocol, and come back as that.
    /// </summary>
    private static readonly Dictionary<string, string> ByNames = new(StringComparer.Ordinal)
    {
        ["css selector"] = "CssSelector",
        ["xpath"] = "XPath",
        ["link text"] = "LinkText",
        ["partial link text"] = "PartialLinkText",
        ["tag name"] = "TagName",
    };

    /// <summary>
    /// Notes on the exception which step it came out of, unless an inner step already did — and
    /// returns <c>false</c>, so that, used as an exception filter, it catches nothing.
    /// </summary>
    internal static bool Mark(Exception exception, Step step, int? number, int position)
    {
        if (!exception.Data.Contains(StepKey))
            exception.Data[StepKey] = new FailedStep(number, position, step);

        return false;
    }

    /// <summary>
    /// What a failed run says about itself: the step it stopped on, when <see cref="Playback"/> marked
    /// one, and what the exception says.
    /// </summary>
    /// <param name="exception">What the run threw.</param>
    /// <param name="slug">The story.</param>
    /// <param name="language">The language being filmed, or <c>null</c>.</param>
    /// <param name="run">What the run was for: <c>frames</c>, <c>record</c> or <c>measure</c>.</param>
    /// <param name="screenshot">The picture of the page, relative to the run's folder, or <c>null</c>.</param>
    public static FailureDocument Describe(Exception exception, string slug, string? language, string run, string? screenshot)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var failed = exception.Data[StepKey] as FailedStep;
        var shown = Unwrap(exception);
        var said = Render.Scan.SecretDetectors.Hide(shown.Message);
        var message = said.Length > MessageLimit ? said[..MessageLimit] + " …" : said;

        return new FailureDocument(
            Json.FormatVersion,
            slug,
            language,
            run,
            failed?.Number,
            failed?.Position ?? 0,
            failed is null ? "unknown" : KindName(failed.Step.Kind),
            failed is null
                ? []
                : failed.Step.Languages.ToDictionary(l => l, l => string.Join(" ", failed.Step.CuesFor(l)), StringComparer.Ordinal),
            shown.GetType().Name,
            message,
            LocatorIn(exception) is { } locator ? Render.Scan.SecretDetectors.Hide(locator) : null,
            SourceOf(exception, failed?.Step),
            screenshot);
    }

    /// <summary>
    /// The project's own lines the exception came through — see <see cref="SourceOf(Exception)"/> — and,
    /// last, the line the failed step's action is written on, which the stack does not always show.
    /// </summary>
    internal static IReadOnlyList<string> SourceOf(Exception exception, Step? step)
    {
        var found = SourceOf(exception).ToList();

        // A step Cueline composed itself (work off camera made of several parts) points at Cueline,
        // not at the story; its parts' own lines are on the stack when they fail.
        if (step is not null
            && step.Action.Method.Module.Assembly != typeof(Step).Assembly
            && SourceLine.Of(step.Action.Method) is { } line
            && !found.Contains(line, StringComparer.Ordinal))
        {
            found.Add(line);
        }

        return found;
    }

    /// <summary>Writes where the run stopped, and returns where it landed.</summary>
    public static string Write(FailureDocument failure, string directory)
        => Json.Write(failure, directory, FileName);

    /// <summary>Where an earlier run stopped, or <c>null</c> when it did not.</summary>
    public static FailureDocument? TryRead(string directory)
    {
        var path = Path.Combine(directory, FileName);

        return File.Exists(path) ? Json.Read<FailureDocument>(path) : null;
    }

    /// <summary>Removes what an earlier run wrote, so a run that succeeds never reports the last one's failure.</summary>
    public static void Clear(string directory)
    {
        foreach (var name in new[] { FileName, ScreenshotFileName })
        {
            var path = Path.Combine(directory, name);

            if (File.Exists(path))
                File.Delete(path);
        }
    }

    /// <summary>
    /// What the step was waiting for, in the first message on the way down to the innermost exception
    /// that names it — a Selenium wait reports its timeout on top, and the element it could not find
    /// only in the exception it gave up on.
    /// </summary>
    internal static string? LocatorIn(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (LocatorIn(Unwrap(current).Message) is { } found)
                return found;
        }

        return null;
    }

    /// <summary>
    /// What the step was waiting for, when the message says. Playwright ends a timeout with a call log
    /// whose <c>waiting for …</c> line names the locator, written as the code wrote it. On Selenium it
    /// is the <c>By</c>, written as Selenium describes it (<c>By.CssSelector: input[name='search']</c>):
    /// the way Cueline's own waits name it, or read back from WebDriver's <c>no such element</c>.
    /// </summary>
    public static string? LocatorIn(string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var waiting = WaitingFor().Match(message);

        if (waiting.Success)
            return waiting.Groups["what"].Value.Trim();

        var named = Named().Match(message);

        if (named.Success)
            return named.Value;

        var by = SeleniumBy().Match(message);

        if (by.Success)
            return by.Value.Trim();

        var located = Unlocated().Match(message);

        return located.Success && ByNames.TryGetValue(located.Groups["how"].Value, out var how)
            ? $"By.{how}: {Regex.Unescape(located.Groups["what"].Value)}"
            : null;
    }

    /// <summary>
    /// Where in the project's own code the exception came from, nearest first, as <c>file:line</c>.
    /// Frames of Cueline, Playwright, the test frameworks and the runtime are left out: what is left
    /// is the story and its page objects, which is where a fix goes.
    /// </summary>
    public static IReadOnlyList<string> SourceOf(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var found = new List<string>();

        for (var current = exception; current is not null; current = current.InnerException)
        {
            foreach (Match frame in Frame().Matches(current.StackTrace ?? string.Empty))
            {
                var method = frame.Groups["method"].Value;

                if (Foreign(method))
                    continue;

                var at = $"{frame.Groups["file"].Value.Trim()}:{frame.Groups["line"].Value}";

                if (!found.Contains(at, StringComparer.Ordinal))
                    found.Add(at);

                if (found.Count == 5)
                    return found;
            }
        }

        return found;
    }

    private static bool Foreign(string method)
        => method.StartsWith("Cueline.", StringComparison.Ordinal)
            || method.StartsWith("Microsoft.", StringComparison.Ordinal)
            || method.StartsWith("OpenQA.", StringComparison.Ordinal)
            || method.StartsWith("System.", StringComparison.Ordinal)
            || method.StartsWith("Xunit.", StringComparison.Ordinal)
            || method.StartsWith("NUnit.", StringComparison.Ordinal);

    /// <summary>The exception that says something: an aggregate of one is its one.</summary>
    private static Exception Unwrap(Exception exception)
        => exception is AggregateException { InnerExceptions.Count: 1 } aggregate ? Unwrap(aggregate.InnerExceptions[0]) : exception;

    private static string KindName(StepKind kind) => kind switch
    {
        StepKind.Still => "still",
        StepKind.Clip => "clip",
        StepKind.OffCamera => "off-camera",
        _ => "action",
    };

    [GeneratedRegex(@"waiting for (?<what>[^\r\n]+)")]
    private static partial Regex WaitingFor();

    [GeneratedRegex(@"(?:Locator|GetBy[A-Za-z]+)\((?:[^()]|\([^()]*\))*\)")]
    private static partial Regex Named();

    [GeneratedRegex(@"By\.[A-Za-z]+: [^\r\n]+?(?= until it |\r?$)", RegexOptions.Multiline)]
    private static partial Regex SeleniumBy();

    [GeneratedRegex(@"Unable to locate element: \{""method"":""(?<how>[^""]+)"",""selector"":""(?<what>(?:[^""\\]|\\.)*)""\}")]
    private static partial Regex Unlocated();

    [GeneratedRegex(@"^\s*at (?<method>[^\r\n]+?) in (?<file>[^\r\n]+):line (?<line>\d+)\s*$", RegexOptions.Multiline)]
    private static partial Regex Frame();

    private sealed record FailedStep(int? Number, int Position, Step Step);
}
