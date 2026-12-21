// Compiled into Cueline and, linked, into Cueline.Analyzers (netstandard2.0). See SettingKey.cs.

namespace Cueline.Artifacts;

/// <summary>One thing wrong with a story or with what <c>cueline.json</c> says about stories.</summary>
/// <param name="code">See <see cref="StoryCodes"/>.</param>
/// <param name="message">What is wrong and what to do, in one or two sentences.</param>
/// <param name="subject">The slug of the story it is about, or <c>null</c> when it is about the file.</param>
internal sealed class StoryProblem(string code, string message, string? subject = null)
{
    /// <summary>See <see cref="StoryCodes"/>.</summary>
    public string Code { get; } = code;

    /// <summary>What is wrong and what to do.</summary>
    public string Message { get; } = message;

    /// <summary>The slug of the story it is about, or <c>null</c> when it is about the file.</summary>
    public string? Subject { get; } = subject;

    /// <summary><c>CUE001 Story "x" has no meta "category" ...</c></summary>
    public override string ToString() => $"{Code} {Message}";
}
