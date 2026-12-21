using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>
/// A small picture laid on the film: which step it belongs to, when it shows and for how long, what
/// the story asked for, and — when it was taken during the run — the picture that was taken.
/// </summary>
/// <param name="N">Which step.</param>
/// <param name="AtMs">When it begins to show, in the finished film.</param>
/// <param name="Ms">How long it shows, fades included.</param>
/// <param name="Inset">What the story asked for.</param>
/// <param name="Captured">The picture taken during the run, or <c>null</c> for one from a file.</param>
internal sealed record PlacedInset(int N, int AtMs, int Ms, InsetEntry Inset, TimelineInsetEntry? Captured = null);
