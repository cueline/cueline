namespace Cueline.Cli.Documents;

/// <summary>One board of the plan shown to the person.</summary>
internal sealed record BoardPlan(int Number, string Heading, IReadOnlyList<string> Points, string Narration, string? Scene);
