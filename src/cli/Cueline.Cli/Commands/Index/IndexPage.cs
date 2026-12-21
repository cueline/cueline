using System.Text.Json.Nodes;

using Cueline.Artifacts;

namespace Cueline.Cli.Commands;

/// <summary>The page <c>cueline index</c> writes, before it is written.</summary>
/// <param name="Path">Where it goes.</param>
/// <param name="Data">Everything it shows, as written into it.</param>
/// <param name="Title">Its title in its first language.</param>
/// <param name="Language">Its first language.</param>
/// <param name="Films">How many stories it lists.</param>
/// <param name="Warnings">What was left out, and why.</param>
/// <param name="Config">The project's settings it was made from.</param>
internal sealed record IndexPage(
    string Path, JsonObject Data, string Title, string Language, int Films, IReadOnlyList<string> Warnings, ProjectConfig Config);
