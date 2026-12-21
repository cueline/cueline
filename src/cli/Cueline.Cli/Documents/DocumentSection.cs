namespace Cueline.Cli.Documents;

/// <summary>One board of a <see cref="DocumentFilm"/>.</summary>
/// <param name="Heading">The board's heading, or <c>null</c> for the opening board that carries the film's title.</param>
/// <param name="Points">What appears on it, one by one.</param>
/// <param name="Narration">What the narrator says over it; empty for a board shown in silence.</param>
/// <param name="Scene">A page of the person's own to show instead of the board, or <c>null</c>.</param>
internal sealed record DocumentSection(string? Heading, IReadOnlyList<string> Points, string Narration, string? Scene);
