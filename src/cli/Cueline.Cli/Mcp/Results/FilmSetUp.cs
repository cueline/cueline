namespace Cueline.Cli.Mcp;

/// <summary>What setup_film changed.</summary>
internal sealed record FilmSetUp(string File, IReadOnlyList<string> Changed, string? Note = null);
