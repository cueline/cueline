using System.Net;

using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary><c>cueline voices</c>: which voices each language's engine has, with the one in use starred.</summary>
public sealed class VoicesTests
{
    private const string PiperIndex = """
        {
          "pl_PL-gosia-medium": { "quality": "medium", "language": { "code": "pl_PL", "name_english": "Polish", "country_english": "Poland" } },
          "pl_PL-darkman-medium": { "quality": "medium", "language": { "code": "pl_PL", "name_english": "Polish", "country_english": "Poland" } }
        }
        """;

    private static readonly Language Polish = Language.Parse("pl");

    /// <summary>
    /// Why: the list is read to choose a voice, so the one the project uses now is marked — whatever
    /// case cueline.json wrote it in — and a Piper voice is said to need installing before it plays.
    /// </summary>
    [Fact]
    public async Task Lists_the_languages_engine_with_the_voice_in_use_starred()
    {
        var render = Render(new VoiceChoice("piper", "PL_PL-GOSIA-MEDIUM"));
        using var output = new StringWriter();

        await Voices.ListAsync(render, Polish, engine: null, output, new FakeHttp().Answer(HttpStatusCode.OK, PiperIndex).Client);

        var lines = output.ToString().Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        Assert.Contains("piper      pl — 2 voice(s)", lines);
        Assert.Contains(lines, l => l.StartsWith("  * pl_PL-gosia-medium ", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("    pl_PL-darkman-medium ", StringComparison.Ordinal));
        Assert.Contains("  Piper needs the voice on disk first: cueline install piper --voice <voice>", lines);
        Assert.Contains("Hear one: cueline voices --sample <lang> [--engine <engine> --voice <voice>]", lines);
    }

    /// <summary>
    /// Why: a language with no voice in cueline.json is narrated by Piper, so Piper's voices are the
    /// ones listed for it — and none is starred, because none was chosen.
    /// </summary>
    [Fact]
    public async Task A_language_without_a_voice_lists_pipers_with_none_starred()
    {
        var render = new RenderConfig { Languages = [Polish] };
        using var output = new StringWriter();

        await Voices.ListAsync(render, language: null, engine: null, output, new FakeHttp().Answer(HttpStatusCode.OK, PiperIndex).Client);

        var said = output.ToString();
        Assert.Contains("piper      pl — 2 voice(s)", said, StringComparison.Ordinal);
        Assert.DoesNotContain("  * ", said, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: an engine the project defines is a program Cueline only runs; it cannot be asked for its
    /// voices, and saying so beats listing none as if it had none.
    /// </summary>
    [Fact]
    public async Task A_program_the_project_defines_is_said_to_list_its_own_voices()
    {
        var render = new RenderConfig
        {
            Languages = [Polish],
            Engines = new Dictionary<string, EngineConfig> { ["my-tts"] = new("my-tts", ["{out}"], "wav") },
        };
        using var output = new StringWriter();

        await Voices.ListAsync(render, language: null, engine: "my-tts", output);

        Assert.Contains("my-tts     all: 'my-tts' is a program this project defines", output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: naming the engine the project already uses is no change of voice, so the voice's own
    /// settings still go with it to the sample.
    /// </summary>
    [Fact]
    public void Naming_the_configured_engine_keeps_the_configured_voices_settings()
    {
        var render = Render(new VoiceChoice("azure", "pl-PL-AgnieszkaNeural") { Rate = "-8%", Style = "calm" });

        var choice = Voices.Choice(render, Polish, engine: "azure", voice: null, rate: null);

        Assert.Equal(("pl-PL-AgnieszkaNeural", "-8%", "calm"), (choice.Voice, choice.Rate, choice.Style));
    }

    [Fact]
    public void A_rate_on_the_command_line_takes_the_place_of_the_configured_one()
    {
        var render = Render(new VoiceChoice("azure", "pl-PL-AgnieszkaNeural") { Rate = "-8%", Style = "calm" });

        var choice = Voices.Choice(render, Polish, engine: null, voice: null, rate: "+10%");

        Assert.Equal(("+10%", "calm"), (choice.Rate, choice.Style));
    }

    private static RenderConfig Render(VoiceChoice voice) => new()
    {
        Languages = [Polish],
        Voices = new Dictionary<Language, VoiceChoice> { [Polish] = voice },
    };
}
