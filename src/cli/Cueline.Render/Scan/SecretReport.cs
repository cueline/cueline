namespace Cueline.Render.Scan;

/// <summary>What a scan found in one film.</summary>
/// <param name="Film">The film.</param>
/// <param name="Reader">What read the text.</param>
/// <param name="FramesRead">How many frames were read.</param>
/// <param name="Findings">What was found, in the order it first showed.</param>
/// <param name="Allowed">How many matches the allowlist let through.</param>
internal sealed record SecretReport(string Film, string Reader, int FramesRead, IReadOnlyList<SecretFinding> Findings, int Allowed)
{
    /// <summary>The report as lines to print — never with a whole secret in them.</summary>
    public IReadOnlyList<string> Lines()
    {
        var lines = new List<string>
        {
            $"scanned    {Film}",
            $"read       {FramesRead} frame(s) with {Reader}{(Allowed > 0 ? $"; {Allowed} match(es) allowed by \"encoding.secretScan.allow\"" : string.Empty)}",
        };

        if (Findings.Count == 0)
        {
            lines.Add("found      nothing that looks like an e-mail address, a token, a password or a card number");

            return lines;
        }

        foreach (var f in Findings)
        {
            var until = f.LastMs > f.FirstMs ? $", until {Time(f.LastMs)}" : string.Empty;

            lines.Add($"frame {Time(f.FirstMs)}  visible {f.Kind}: {f.Masked}  (sample {f.Frame}{until})");
        }

        lines.Add($"found      {Findings.Count} thing(s) that should not be in a published film — look at those moments before publishing");

        return lines;
    }

    private static string Time(int ms) => CueTimes.Clock(ms, hours: ms >= 3_600_000);
}
