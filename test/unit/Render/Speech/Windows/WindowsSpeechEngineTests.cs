using Cueline.Render;
using Cueline.Render.Speech;
using Cueline.Render.Spoken;

namespace Cueline.Tests;

/// <summary>"engine": "windows": the voices installed in Windows — nothing here is spoken.</summary>
public sealed class WindowsSpeechEngineTests
{
    private const string NoSuchVoice = "no-such-voice";

    /// <summary>
    /// Why: cueline.json names a voice as people say it or as Windows does, in any case.
    /// </summary>
    [Theory]
    [InlineData("Paulina", true)]
    [InlineData("pAULINA", true)]
    [InlineData("Microsoft Paulina", true)]
    [InlineData("microsoft paulina", true)]
    [InlineData("Paul", false)]
    [InlineData("Microsoft Zira", false)]
    public void Names_takes_the_short_and_the_full_name_in_any_case(string voice, bool expected)
        => Assert.Equal(expected, WindowsSpeechEngine.Names(voice, new VoiceInfo("Paulina", "pl-PL", "female")));

    /// <summary>
    /// Why: the text of a story is data, not markup, and the language is left for the found voice to fill in.
    /// </summary>
    [Fact]
    public void Ssml_from_text_escapes_it_and_leaves_the_language_open()
    {
        var ssml = WindowsSpeechEngine.Ssml(SpokenLine.Text("A < B & \"C\"\u0001"));

        Assert.Contains("xml:lang=\"und\"", ssml, StringComparison.Ordinal);
        Assert.Contains("A &lt; B &amp; \"C\"</speak>", ssml, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: what the engine says it supports has to reach the SSML Windows is given.
    /// </summary>
    [Fact]
    public void Preview_writes_every_supported_pronunciation_feature()
    {
        var line = new SpokenLine(
        [
            new AliasNode("SQL", "sequel"),
            new PhonemeNode("Zorbic", "zɔrbit͡s", "Zorbits"),
            new SayAsNode("characters", null, "123"),
            new PauseNode(250),
            new EmphasisNode([new WordsNode("now")]),
        ]);
        var engine = new WindowsSpeechEngine();
        var voice = new VoiceChoice("windows", "Paulina");

        var ssml = engine.Preview(line, voice, Language.Parse("pl"));
        var can = engine.CapabilitiesFor(voice);

        Assert.True(can is { Alias: true, Phonemes: true, Spell: true, SayAs: true, Pause: true, Emphasis: true });
        Assert.Contains("<sub alias=\"sequel\">SQL</sub>", ssml, StringComparison.Ordinal);
        Assert.Contains("ph=\"zɔrbit͡s\">Zorbic</phoneme>", ssml, StringComparison.Ordinal);
        Assert.Contains("<say-as interpret-as=\"characters\">123</say-as>", ssml, StringComparison.Ordinal);
        Assert.Contains("<break time=\"250ms\"", ssml, StringComparison.Ordinal);
        Assert.Contains("<emphasis level=\"moderate\">now</emphasis>", ssml, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: "windows" is built in; a voice for it needs no entry in "engines".
    /// </summary>
    [Fact]
    public void For_windows_gives_the_built_in_engine()
    {
        Assert.IsType<WindowsSpeechEngine>(CloudEngines.For(new RenderConfig())("windows"));
        Assert.IsType<WindowsSpeechEngine>(CloudEngines.CatalogFor("windows", new RenderConfig()));
    }

    /// <summary>
    /// Why: on another system the run has to say why nothing is spoken.
    /// </summary>
    [Fact]
    public async Task Speaking_and_listing_away_from_Windows_say_it_needs_Windows()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has the engine.");

        var engine = new WindowsSpeechEngine();
        using var folder = new TempFolder();

        var speaking = await Assert.ThrowsAsync<RenderException>(() => engine.SpeakAsync(
            "Hi.", "Zira", Language.Parse("en"), Path.Combine(folder, "a.wav"), CancellationToken.None));
        var listing = await Assert.ThrowsAsync<RenderException>(() => engine.ListVoicesAsync(null, CancellationToken.None));

        Assert.Contains("needs Windows", speaking.Message, StringComparison.Ordinal);
        Assert.Contains("needs Windows", listing.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a misspelt voice must not be replaced by another one; the person is told which there are.
    /// Windows only lists its voices here.
    /// </summary>
    [Fact]
    public async Task A_missing_voice_is_an_error_that_lists_the_installed_ones()
    {
        var installed = await InstalledAsync();
        var engine = new WindowsSpeechEngine();
        using var folder = new TempFolder();
        var file = Path.Combine(folder, "a.wav");

        var error = await Assert.ThrowsAsync<RenderException>(
            () => engine.SpeakAsync("Hi.", NoSuchVoice, Language.Parse("en"), file, CancellationToken.None));

        Assert.Contains($"'{NoSuchVoice}' is not installed", error.Message, StringComparison.Ordinal);
        Assert.All(installed, v => Assert.Contains($"{v.Id} ({v.Language})", error.Message, StringComparison.Ordinal));
        Assert.False(File.Exists(file));
    }

    /// <summary>
    /// Why: <c>cueline voices</c> offers each language its own voices, by the short name.
    /// </summary>
    [Fact]
    public async Task Cueline_voices_lists_the_voices_of_the_language_asked_for()
    {
        var installed = await InstalledAsync();
        var first = installed[0];
        using var output = new StringWriter();
        var render = new RenderConfig
        {
            Languages = [Language.Parse(first.Language)],
            Voices = new Dictionary<Language, VoiceChoice> { [Language.Parse(first.Language)] = new("windows", first.Id) },
        };

        await Cueline.Cli.Commands.Voices.ListAsync(render, language: null, engine: null, output);

        var listed = output.ToString();
        var same = installed.Count(v => VoiceInfo.SameLanguage(v.Language, first.Language));

        Assert.Contains($"{first.Language} — {same} voice(s)", listed, StringComparison.Ordinal);
        Assert.Contains($"  * {first.Id} ", listed, StringComparison.Ordinal);
        Assert.DoesNotContain("Microsoft ", first.Id, StringComparison.Ordinal);
    }

    private static async Task<IReadOnlyList<VoiceInfo>> InstalledAsync()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows has these voices.");

        var installed = await new WindowsSpeechEngine().ListVoicesAsync(null, CancellationToken.None);

        Assert.SkipWhen(installed.Count == 0, "No voice is installed on this machine.");

        return installed;
    }
}
