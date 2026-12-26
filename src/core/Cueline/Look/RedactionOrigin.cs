namespace Cueline;

/// <summary>
/// Which step is being played, so a warning about a cover can name it: <c>IScene.RedactAsync</c> is
/// handed the covers alone.
/// </summary>
internal static class RedactionOrigin
{
    /// <summary>What a selector of <c>look.redact</c> is said to come from.</summary>
    public const string Project = "look.redact.selectors in cueline.json";

    private static readonly AsyncLocal<string?> Current = new();

    /// <summary>The step being played, or "a step" for a cover asked for outside of one.</summary>
    public static string Step
    {
        get => Current.Value ?? "a step";
        set => Current.Value = value;
    }
}
