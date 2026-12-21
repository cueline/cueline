namespace Cueline.Artifacts;

/// <summary>
/// Where a story stopped, when a run asked for by the command line failed on a step — written so a
/// person, or an agent fixing the story, can go straight to the line to change.
/// <para>
/// The test runner already prints the exception, among everything else it prints. This file says the
/// same thing in a shape that needs no reading of a log: which step, what it was meant to say, what
/// it was looking for, where in the story's source, and what the page looked like at that moment.
/// It is written beside the run's other files and removed when the next run starts, so a file that
/// is there belongs to the last run.
/// </para>
/// </summary>
/// <param name="Cueline">The format's version.</param>
/// <param name="Slug">The story.</param>
/// <param name="Language">The language being filmed, or absent when the story is filmed once.</param>
/// <param name="Run">What the run was for: <c>frames</c>, <c>record</c> or <c>measure</c>.</param>
/// <param name="Step">
/// The step's number, as the guide numbers it — absent for work done off camera, which has none.
/// </param>
/// <param name="Position">The step's place in the list <c>Story()</c> returns, counted from 1, off-camera work included.</param>
/// <param name="Kind">What the step is: <c>action</c>, <c>still</c>, <c>clip</c> or <c>off-camera</c>.</param>
/// <param name="Cue">The step's narration, per language, paragraphs joined by a space.</param>
/// <param name="Exception">The exception's type, without its namespace.</param>
/// <param name="Message">The exception's message, as thrown.</param>
/// <param name="Locator">
/// What the step was waiting for, when the message names it — Playwright's <c>waiting for …</c> line.
/// </param>
/// <param name="Source">
/// Where in the project's own code it failed, nearest first: <c>file:line</c>, from the stack trace,
/// with Cueline's, Playwright's and the runtime's own frames left out — and, last, the line the
/// step's action is written on, from the debug symbols. Empty without debug symbols.
/// </param>
/// <param name="Screenshot">
/// The page when the step failed, relative to the folder this file is in — absent when none could be
/// taken (a desktop story, or a page that was already gone).
/// </param>
internal sealed record FailureDocument(
    string Cueline,
    string Slug,
    string? Language,
    string Run,
    int? Step,
    int Position,
    string Kind,
    IReadOnlyDictionary<string, string> Cue,
    string Exception,
    string Message,
    string? Locator,
    IReadOnlyList<string> Source,
    string? Screenshot)
{
    /// <summary>Name this file always has, in the run's own folder.</summary>
    public const string FileName = "failure.json";

    /// <summary>Name of the picture of the page, beside this file.</summary>
    public const string ScreenshotFileName = "failure.png";
}
