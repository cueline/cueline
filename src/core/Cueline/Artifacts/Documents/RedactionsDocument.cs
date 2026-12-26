namespace Cueline.Artifacts;

/// <summary>
/// How many places were covered during a run — what the render report says, so a film recorded on
/// near-real data shows how much of it was hidden before anyone publishes it.
/// </summary>
/// <param name="Cueline">The format's version.</param>
/// <param name="Places">
/// Distinct things covered: an element, a field, or one match of a pattern in one piece of text.
/// The same element covered again in a later step, or after the page redraws it, counts once.
/// </param>
/// <param name="Unread">The selectors the page could not read, or <c>null</c> when it read them all.</param>
/// <param name="Missing">
/// The desktop controls never found, so never covered, each named in <see cref="UnreadSelector.Selector"/>; <c>null</c> when all were.
/// </param>
/// <param name="Warnings">
/// What the render report has to warn about the covering, each in a sentence — a frame covered whole because
/// nothing inside it could be — or <c>null</c> when there is nothing.
/// </param>
internal sealed record RedactionsDocument(
    string Cueline,
    int Places,
    IReadOnlyList<UnreadSelector>? Unread = null,
    IReadOnlyList<UnreadSelector>? Missing = null,
    IReadOnlyList<string>? Warnings = null);

/// <summary>A selector the page could not read, so it covered nothing.</summary>
/// <param name="Selector">The selector as it was written.</param>
/// <param name="From">The step, or the project setting, that named it.</param>
internal sealed record UnreadSelector(string Selector, string From);
