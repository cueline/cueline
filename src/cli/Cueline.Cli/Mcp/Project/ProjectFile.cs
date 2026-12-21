namespace Cueline.Cli.Mcp;

/// <summary>A file of the project and what is in it.</summary>
/// <param name="Path">Its full path.</param>
/// <param name="Content">Its text.</param>
internal sealed record ProjectFile(string Path, string Content);
