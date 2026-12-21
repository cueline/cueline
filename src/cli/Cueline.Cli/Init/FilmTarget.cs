namespace Cueline.Cli;

/// <summary>What a project made by <c>cueline init</c> films.</summary>
public enum FilmTarget
{
    /// <summary>A web application, in a browser Playwright drives. The default.</summary>
    Web,

    /// <summary>A Windows desktop application, through UI Automation (<c>Cueline.Desktop</c>).</summary>
    Desktop,
}
