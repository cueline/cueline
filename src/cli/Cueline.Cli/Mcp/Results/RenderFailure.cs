using Cueline.Artifacts;
using Cueline.Render.Scan;

namespace Cueline.Cli.Mcp;

/// <summary>Where a render stopped, for an agent to fix. See <see cref="FailureDocument"/>.</summary>
/// <param name="Slug">The story.</param>
/// <param name="Language">The language being filmed, or <c>null</c>.</param>
/// <param name="Run">frames, record or measure.</param>
/// <param name="Step">The step's number, or <c>null</c> off camera.</param>
/// <param name="Position">The step's place in Story()'s list, from 1.</param>
/// <param name="Kind">action, still, clip or off-camera.</param>
/// <param name="Cue">The step's narration per language.</param>
/// <param name="Exception">The exception's type.</param>
/// <param name="Message">Its message.</param>
/// <param name="Locator">What the step waited for, when the message names it.</param>
/// <param name="Source">The project's own file:line, nearest first.</param>
/// <param name="Screenshot">The page when it failed, a full path, or <c>null</c>.</param>
internal sealed record RenderFailure(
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
    /// <summary>The document as the agent is shown it: the screenshot as a full path.</summary>
    public static RenderFailure From(FailureDocument failure, string folder)
        => new(
            failure.Slug,
            failure.Language,
            failure.Run,
            failure.Step,
            failure.Position,
            failure.Kind,
            failure.Cue,
            failure.Exception,
            // Hidden again: a failure.json written by another language's tests was not.
            SecretDetectors.Hide(failure.Message),
            failure.Locator is { } locator ? SecretDetectors.Hide(locator) : null,
            failure.Source,
            failure.Screenshot is { } picture && System.IO.File.Exists(Path.Combine(folder, picture))
                ? Path.GetFullPath(Path.Combine(folder, picture))
                : null);
}
