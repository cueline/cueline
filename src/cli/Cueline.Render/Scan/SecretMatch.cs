namespace Cueline.Render.Scan;

/// <summary>One thing in a line of text that looks like a secret.</summary>
/// <param name="Kind">What it looks like, in words: <c>e-mail address</c>, <c>card number</c>, ...</param>
/// <param name="Value">What was seen. Never printed as it is: see <see cref="Masked"/>.</param>
internal sealed record SecretMatch(string Kind, string Value)
{
    /// <summary>The value as it may be printed: its length, and at most its first and last two characters (see <see cref="SecretDetectors.Mask"/>).</summary>
    public string Masked => SecretDetectors.Mask(Value, Kind);
}
