namespace Cueline.Cli;

/// <summary>Reads the driver named on the command line, or answered in the wizard.</summary>
internal static class Drivers
{
    /// <summary>The question the wizard asks, before the languages; film scripts wait for its first words.</summary>
    public const string Question = "Which library drives the browser?";

    /// <summary>The answers, the default first, with what each one means for whoever picks it.</summary>
    public static IReadOnlyList<(string Name, string Meaning)> Choices { get; } =
    [
        ("playwright", "Playwright: Cueline brings it, and the Chromium it drives is one command away"),
        ("selenium", "Selenium WebDriver: your Chrome, its driver fetched by Selenium Manager"),
    ];

    /// <summary>The driver named, or Playwright when none is.</summary>
    public static BrowserDriver Parse(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        null or "" or "playwright" => BrowserDriver.Playwright,
        "selenium" => BrowserDriver.Selenium,
        _ => throw new CuelineException($"'{name}' is not a browser driver cueline init knows. Use playwright or selenium."),
    };

}
