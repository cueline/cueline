namespace Cueline.Cli.Installers;

/// <summary>
/// How a program gets onto this machine: the command that installs it and where it ends up — or, when
/// there is nothing Cueline should run for you, what to do by hand.
/// </summary>
/// <param name="Program">What to run, or <c>null</c> when it has to be done by hand.</param>
/// <param name="Arguments">What to hand it.</param>
/// <param name="Lands">Where the program ends up, in words a person can go and look at.</param>
/// <param name="Manual">What to do by hand when <paramref name="Program"/> is <c>null</c>.</param>
internal sealed record InstallPlan(string? Program, IReadOnlyList<string> Arguments, string Lands, string? Manual = null)
{
    /// <summary>The command as a person would type it.</summary>
    public string CommandLine => Program is null
        ? Manual ?? string.Empty
        : string.Join(' ', new[] { Program }.Concat(Arguments.Select(a => a.Contains(' ', StringComparison.Ordinal) ? $"\"{a}\"" : a)));
}
