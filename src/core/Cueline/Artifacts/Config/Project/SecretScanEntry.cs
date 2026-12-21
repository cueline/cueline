namespace Cueline.Artifacts;

/// <summary>
/// Reading the finished film for secrets — e-mail addresses, tokens, passwords, card numbers — with
/// OCR: <c>"encoding": { "secretScan": { "mode": "warn", "allow": ["demo@acme\\.io"] } }</c>.
/// <para>
/// Off unless a project asks: it reads a frame every few seconds with Windows' OCR, which takes a
/// while, and only Windows has it. <c>cueline scan</c> does the same on demand, whatever this says.
/// </para>
/// </summary>
internal sealed record SecretScanEntry
{
    /// <summary>
    /// <c>"off"</c> (the default) does not look; <c>"warn"</c> says what it saw and keeps the film;
    /// <c>"fail"</c> sets the film aside and stops the render.
    /// </summary>
    public string Mode { get; init; } = "off";

    /// <summary>
    /// What may be seen: regular expressions, each matched against the whole of a finding, case
    /// ignored — the demo account's address, the fake key a film shows on purpose. Addresses at
    /// example.com, example.org, example.net and the .test, .example, .invalid and .localhost
    /// domains are always allowed: nobody receives mail there.
    /// </summary>
    public string[] Allow { get; init; } = [];
}
