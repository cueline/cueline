namespace Cueline.Cli;

/// <summary>Reads the target named on the command line.</summary>
internal static class Targets
{
    /// <summary>The target named, or the web when none is.</summary>
    public static FilmTarget Parse(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        null or "" or "web" => FilmTarget.Web,
        "desktop" => FilmTarget.Desktop,
        _ => throw new CuelineException($"'{name}' is not something cueline init can film. Use web or desktop."),
    };
}
