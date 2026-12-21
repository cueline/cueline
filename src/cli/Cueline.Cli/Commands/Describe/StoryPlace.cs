namespace Cueline.Cli.Commands;

/// <summary>Where a story stands: what its number in its line is counted from.</summary>
/// <param name="Slug">The story.</param>
/// <param name="Order">Its <c>Order</c>; 0 or below for no place.</param>
/// <param name="Line">The line it names, or <c>null</c> for the default line.</param>
internal sealed record StoryPlace(string Slug, int Order, string? Line);
