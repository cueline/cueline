namespace Cueline.Cli;

/// <summary>Which kind of operating system a command is running on, as far as installing things goes.</summary>
internal enum HostOs
{
    /// <summary>Windows: winget.</summary>
    Windows,

    /// <summary>macOS: Homebrew.</summary>
    MacOS,

    /// <summary>Linux: the distribution's own package manager, which needs root.</summary>
    Linux,
}
