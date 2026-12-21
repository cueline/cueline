namespace Cueline.Cli;

/// <summary>One story as the checks see it: what it publishes as, the line it names, its Order and what it says itself.</summary>
/// <param name="Slug">What it publishes as.</param>
/// <param name="Line">The line it names, or <c>null</c>.</param>
/// <param name="Order">Its Order; 0 for none.</param>
/// <param name="Meta">What it says with <c>[CuelineMeta]</c> — without the defaults filled in.</param>
internal sealed record CheckedStory(string Slug, string? Line, int Order, IReadOnlyDictionary<string, string> Meta);
