using Cueline.Artifacts;

namespace Cueline.Cli.Commands;

/// <summary>A step marked as new in a release: it opens a chapter.</summary>
/// <param name="Number">The step's number.</param>
/// <param name="Entry">The step, as <c>steps.json</c> carries it.</param>
internal sealed record ReleaseStep(int Number, StepEntry Entry)
{
    /// <summary>The chapter the step opens in <paramref name="language"/>, or <c>null</c>.</summary>
    public string? ChapterFor(string language) => ChapterOf(Entry, language);

    /// <summary>The chapter a step opens in <paramref name="language"/>, or <c>null</c>.</summary>
    public static string? ChapterOf(StepEntry step, string language)
        => step.Lines is { } lines && lines.TryGetValue(language, out var line) ? line.Chapter : null;
}
