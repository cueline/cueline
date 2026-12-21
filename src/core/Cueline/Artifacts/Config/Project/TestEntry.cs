namespace Cueline.Artifacts;

/// <summary>
/// The command that plays a project's stories when they are not in a .NET assembly:
/// <c>"test": { "command": "npx playwright test -g {story}", "cwd": ".", "env": { } }</c>.
/// <para>
/// With a command here, <c>cueline render &lt;slug&gt;</c> needs no assembly and no .NET SDK. It runs
/// the command once per kind of run — describe, measure, record, frames — with the story and the
/// folders in <c>CUELINE_*</c> variables, and the tests write the files of the recording contract
/// (<c>docs/contract</c>) into those folders. Whatever language the tests are in, Cueline only reads
/// what they wrote.
/// </para>
/// </summary>
internal sealed record TestEntry
{
    /// <summary>
    /// The command line, run through the system's shell (<c>sh -c</c>, or <c>cmd /c</c> on Windows).
    /// <c>{story}</c> is replaced by the story's slug and <c>{lang}</c> by the language being filmed
    /// (empty when none), for a test runner whose filter has to be on the command line.
    /// </summary>
    public string? Command { get; init; }

    /// <summary>Where the command starts, relative to the project; the project itself when left out.</summary>
    public string? Cwd { get; init; }

    /// <summary>More environment variables for the command, on top of Cueline's own.</summary>
    public Dictionary<string, string> Env { get; init; } = [];
}
