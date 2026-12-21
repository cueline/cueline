namespace Cueline.Cli.Mcp;

/// <summary>The project create_project made.</summary>
internal sealed record ProjectMade(string Root, IReadOnlyList<string> Languages, string Engine, IReadOnlyDictionary<string, string> Voices, string Next);
