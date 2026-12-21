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
internal sealed record RedactionsDocument(
    string Cueline,
    int Places);
