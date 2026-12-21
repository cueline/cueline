using System.Text.RegularExpressions;

using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>
/// Turns Playwright's "Executable doesn't exist" into the hint <c>cueline render</c> gives: which
/// Chromium build this Playwright drives, and the one command that installs it.
/// <para>
/// A story played straight through <c>dotnet test</c> never passes <c>cueline render</c>'s own check, so
/// without this it meets Playwright's message, which points at <c>playwright.ps1 install</c> — a script
/// the project may not have built yet. The exception stays a <see cref="PlaywrightException"/>, its text
/// still holds Playwright's first line, and Playwright's own exception is its inner one: only the words
/// change.
/// </para>
/// </summary>
internal static partial class MissingBrowser
{
    /// <summary>What Playwright says when the browser it was made for is not on the machine.</summary>
    public const string Marker = "Executable doesn't exist";

    /// <summary>The command that installs the browser; <c>cueline doctor</c> and <c>cueline render</c> name the same.</summary>
    public const string Install = "cueline install browsers";

    /// <summary>
    /// The exception to throw instead of <paramref name="failure"/>, or <c>null</c> when it is not a
    /// missing browser and should go on as it is.
    /// </summary>
    public static PlaywrightException? Explain(PlaywrightException failure, string? playwrightVersion = null)
    {
        ArgumentNullException.ThrowIfNull(failure);

        if (!failure.Message.Contains(Marker, StringComparison.Ordinal))
            return null;

        var version = playwrightVersion ?? PlaywrightVersion();
        var build = Build().Match(failure.Message) is { Success: true } found ? found.Groups[1].Value : null;
        var first = failure.Message.Split('\n', 2)[0].Trim();

        var browser = build is null ? "the Chromium build it expects" : $"Chromium {build}";
        var message =
            $"Playwright {version} drives {browser}, which is not installed — run: {Install}{Environment.NewLine}" +
            $"(Playwright said: {first})";

        return new PlaywrightException(message, failure);
    }

    /// <summary>
    /// The version of the Microsoft.Playwright this story runs on, as NuGet writes it: <c>1.65.1</c>. Its
    /// informational version is no use here — the package stamps <c>1.0.0+&lt;commit&gt;</c> there.
    /// </summary>
    private static string PlaywrightVersion()
        => typeof(IPlaywright).Assembly.GetName().Version?.ToString(3) ?? "?";

    /// <summary>The build in the missing path: <c>…\ms-playwright\chromium_headless_shell-1255\…</c> or <c>chromium-1255</c>.</summary>
    [GeneratedRegex(@"chromium(?:_headless_shell)?-(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex Build();
}
