using System.Globalization;
using System.Text.RegularExpressions;

namespace Cueline.Tests;

/// <summary>
/// The TypeScript package copies a few of the .NET SDK's constants rather than reading them: the redaction
/// presets, the tempos and the clapperboard's timing and colour. This holds the copies to the originals.
/// </summary>
public sealed partial class TypeScriptConstantsTests
{
    /// <summary>
    /// Why: a project names <c>email</c> or <c>card</c> in <c>look.redact</c> once, and a TypeScript story
    /// has to cover exactly what a .NET story covers with it; a preset edited on one side only would
    /// leave data showing in one SDK's films.
    /// </summary>
    [Fact]
    public void The_redaction_presets_are_the_dotnet_ones()
    {
        var text = Read("redaction.ts");
        var block = text[text.IndexOf("REDACT_PRESETS", StringComparison.Ordinal)..];
        block = block[..block.IndexOf("});", StringComparison.Ordinal)];

        var written = PresetLine().Matches(block)
            .ToDictionary(m => m.Groups["name"].Value, m => m.Groups["pattern"].Value.Replace(@"\\", @"\", StringComparison.Ordinal));

        Assert.Equal(RedactLook.Presets.OrderBy(p => p.Key, StringComparer.Ordinal), written.OrderBy(p => p.Key, StringComparer.Ordinal));
    }

    /// <summary>
    /// Why: the same story is measured and filmed at the same pace in either SDK, so its narration fits
    /// the same way; and the renderer finds a TypeScript take's clapperboard by the .NET colour and timing.
    /// </summary>
    [Fact]
    public void The_tempos_and_the_clapperboard_are_the_dotnet_ones()
    {
        var text = Read("timeline.ts");

        Assert.Equal(Milliseconds(Tempo.Human), TempoOf(text, "HUMAN"));
        Assert.Equal(Milliseconds(Tempo.Fast), TempoOf(text, "FAST"));
        Assert.Equal((int)SlateCard.DefaultHold.TotalMilliseconds, Number(text, "SLATE_HOLD_MS"));
        Assert.Equal(SlateCard.SettleAfterMs, Number(text, "SLATE_SETTLE_MS"));
        Assert.Equal((int)Playback.StillSettle.TotalMilliseconds, Number(text, "STILL_SETTLE_MS"));
        Assert.Matches($"export const SLATE_COLOUR = '{Regex.Escape(SlateCard.Color)}';", text);
    }

    private static string Read(string file)
        => File.ReadAllText(Path.Combine(SourceTree.Root, "packages", "e2e", "src", "core", file)).Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string Milliseconds(Tempo tempo)
        => FormattableString.Invariant(
            $"typingDelayMs: {tempo.TypingDelay.TotalMilliseconds}, cursorTravelMs: {tempo.CursorTravel.TotalMilliseconds}, pauseAfterStepMs: {tempo.PauseAfterStep.TotalMilliseconds}, scrollMs: {tempo.ScrollDuration.TotalMilliseconds}");

    private static string TempoOf(string text, string name)
    {
        var found = Regex.Match(text, $@"export const {name}: Tempo = \{{ (?<body>[^}}]*) \}};");
        Assert.True(found.Success, $"timeline.ts has no {name} tempo.");
        return found.Groups["body"].Value;
    }

    private static int Number(string text, string name)
    {
        var found = Regex.Match(text, $@"export const {name} = (?<value>\d+);");
        Assert.True(found.Success, $"timeline.ts has no {name}.");
        return int.Parse(found.Groups["value"].Value, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"^\s*(?<name>\w+): '(?<pattern>[^']*)',$", RegexOptions.Multiline)]
    private static partial Regex PresetLine();
}
