// Compiled into Cueline and, linked, into Cueline.Analyzers (netstandard2.0). See SettingKey.cs.

namespace Cueline.Artifacts;

/// <summary>A story as far as <see cref="StoryChecks.Orders"/> is concerned: its slug, its line and its <c>Order</c>.</summary>
/// <param name="slug">What it publishes as.</param>
/// <param name="line">The line it is in, resolved — the default line for a story that names none — or <c>null</c> for none.</param>
/// <param name="order">Its <c>Order</c>; 0 for none.</param>
internal sealed class OrderedStory(string slug, string? line, int order)
{
    /// <summary>What it publishes as.</summary>
    public string Slug { get; } = slug;

    /// <summary>The line it is in, or <c>null</c> for none.</summary>
    public string? Line { get; } = line;

    /// <summary>Its <c>Order</c>; 0 for none.</summary>
    public int Order { get; } = order;
}
