namespace Cueline.Cli.Mcp;

/// <summary>What a render did.</summary>
/// <param name="Success">Whether it finished.</param>
/// <param name="Slug">The story.</param>
/// <param name="Mode">frames-only, film, or film, silent.</param>
/// <param name="ExitCode">The command's exit code.</param>
/// <param name="TimedOut">Whether it was stopped for running too long.</param>
/// <param name="Seconds">How long it ran.</param>
/// <param name="BuildErrors">The compiler's errors, when the build failed.</param>
/// <param name="Failure">Where the story stopped, when a step failed.</param>
/// <param name="OtherFailures">Failures of other languages' runs of the same render.</param>
/// <param name="Error">The command's own sentence about what went wrong.</param>
/// <param name="Guides">The guides, per language.</param>
/// <param name="Report">Where the whole log is kept (read_report).</param>
/// <param name="Output">The last lines it printed.</param>
/// <param name="Next">What to do now.</param>
internal sealed record RenderResult(
    bool Success,
    string Slug,
    string Mode,
    int ExitCode,
    bool TimedOut,
    double Seconds,
    IReadOnlyList<string> BuildErrors,
    RenderFailure? Failure,
    IReadOnlyList<RenderFailure> OtherFailures,
    string? Error,
    IReadOnlyList<GuideWritten> Guides,
    string? Report,
    string Output,
    string Next)
{
    /// <summary>A render that never started, because the project did not build.</summary>
    public static RenderResult BuildFailed(string slug, IReadOnlyList<string> errors, string output, bool timedOut)
        => new(
            false, slug, "build", -1, timedOut, 0, errors, null, [], "The test project did not build.", [], null, output,
            "Fix the build errors, then render again.");
}
