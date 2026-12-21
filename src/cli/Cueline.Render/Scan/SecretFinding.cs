namespace Cueline.Render.Scan;

/// <summary>One secret-looking thing seen in a film: what, when it first showed and how long it stayed.</summary>
/// <param name="Kind">What it looks like.</param>
/// <param name="Masked">What may be printed of it: its length and at most its first and last two characters.</param>
/// <param name="FirstMs">When it first showed, in the film's milliseconds.</param>
/// <param name="LastMs">The last sampled frame it was still in.</param>
/// <param name="Frame">The sampled frame it first showed in, numbered from 1.</param>
/// <param name="Frames">In how many sampled frames it was seen.</param>
internal sealed record SecretFinding(string Kind, string Masked, int FirstMs, int LastMs, int Frame, int Frames);
