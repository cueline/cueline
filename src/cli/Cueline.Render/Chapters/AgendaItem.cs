namespace Cueline.Render;

/// <summary>One line of an agenda slate: what comes, and how long it lasts.</summary>
/// <param name="Title">The chapter's title, in the film's language.</param>
/// <param name="Ms">How long it lasts in the finished film.</param>
internal sealed record AgendaItem(string Title, int Ms);
