using System.Runtime.InteropServices;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Cli.Mcp;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>Which voice is offered, and what a person is told before publishing a film read by it.</summary>
public sealed class VoiceAdvisorTests : IDisposable
{
    private const string Card = "NVIDIA GeForce RTX 4070, 12282 MiB, 8.9, 581.29";

    private readonly TempFolder _temp = new();

    public VoiceAdvisorTests() => Directory.CreateDirectory(_temp);

    public void Dispose() => _temp.Dispose();

    /// <summary>Why: Piper stays the default; Cueline Voice is only suggested where it could run.</summary>
    [Theory]
    [InlineData("pl", false, Card, "cueline-voice", "meets its requirements")]
    [InlineData("en", true, null, "cueline-voice", "installed")]
    [InlineData("pl", false, null, null, "NVIDIA")]
    [InlineData("en", false, "NVIDIA GeForce GTX 1060, 6144 MiB, 6.1, 581.29", null, "NVIDIA")]
    [InlineData("de", true, Card, null, "Polish and English only")]
    public async Task Cueline_voice_is_only_ever_suggested(string language, bool installed, string? smi, string? suggestion, string why)
    {
        var advice = await VoiceAdvisor.AdviseAsync(Machine(installed, smi), Language.Parse(language));

        Assert.Equal("piper", advice.Engine);
        Assert.Equal(suggestion, advice.Suggestion);
        Assert.NotEqual(CloudEngines.Windows, advice.Suggestion);
        Assert.Contains(why, advice.Options.Single(o => o.Engine == CloudEngines.CuelineVoice).Why + advice.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Suggest_voice_and_doctor_give_the_same_advice()
    {
        var machine = Machine(installed: true, smi: null);
        var tools = new BeginnerTools(new ProjectHolder(_temp, null), ChildLauncher.Cueline(), _ => { }) { Machine = machine };
        var output = new StringWriter();

        var advice = await tools.SuggestVoiceAsync("pl");
        File.WriteAllText(Path.Combine(_temp, "cueline.json"), """{ "languages": ["pl"] }""");
        await Doctor.RunAsync(_temp, new Terminal(TextReader.Null, output, interactive: false), machine, fix: false);

        Assert.Equal(CloudEngines.CuelineVoice, advice.Suggestion);
        Assert.Contains($"best free voice here: {advice.Reason}", output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>Why: these voices were fine-tuned from a voice licensed for research only.</summary>
    [Theory]
    [InlineData("pl", "pl_PL-gosia-medium")]
    [InlineData("de", "de_DE-thorsten-medium")]
    [InlineData("fr", "fr_FR-siwis-medium")]
    [InlineData("es", "es_ES-davefx-medium")]
    public async Task A_voice_from_lessac_comes_with_a_caution_in_init_and_mcp(string language, string voice)
    {
        var output = new StringWriter();
        Init.Run(Path.Combine(_temp, "made"), languages: language, output: output);

        await using var mcp = await McpHarness.StartAsync(CuelineServer.BeginnerOptions(Server(), films: Path.Combine(_temp, "films")));
        var made = await mcp.CallAsync("create_project", new() { ["folder"] = "by-agent", ["languages"] = language });
        var changed = await mcp.CallAsync("setup_film", new() { ["engine"] = "piper" });

        Assert.All(
            [output.ToString(), McpHarness.Text(made), McpHarness.Text(changed)],
            said => Assert.Contains($"{voice} was fine-tuned from the Lessac voice", said, StringComparison.Ordinal));
    }

    [Fact]
    public void Init_on_an_existing_project_with_flags_gives_the_cautions_too()
    {
        File.WriteAllText(Path.Combine(_temp, "App.Tests.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <ItemGroup><PackageReference Include="xunit.v3" Version="3.2.0" /></ItemGroup>
            </Project>
            """);
        var output = new StringWriter();

        var exit = Init.Start(_temp, null, null, null, yes: true, new Terminal(TextReader.Null, output, interactive: false), languages: "pl");

        Assert.Equal(0, exit);
        Assert.Contains("Lessac voice", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Openai_and_windows_voices_carry_their_publishing_notice()
    {
        var output = new StringWriter();

        Init.Run(_temp, languages: "en", output: output, flags: new InitFlags { Voices = ["en=openai:alloy"] });

        Assert.Contains(CloudEngines.OpenAiNotice, output.ToString(), StringComparison.Ordinal);
        Assert.Equal(CloudEngines.OpenAiNotice, VoiceChoices.Caution(CloudEngines.OpenAi, "alloy"));
        Assert.Equal(WindowsSpeechEngine.PublishingNotice, VoiceChoices.Caution(CloudEngines.Windows, "Paulina"));
        Assert.Null(VoiceChoices.Caution("piper", "en_US-ljspeech-high"));
    }

    [Theory]
    [InlineData(@"\\server\share\films")]
    [InlineData("//server/share/films")]
    public async Task Create_project_refuses_a_network_folder(string folder)
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.BeginnerOptions(_temp, films: Path.Combine(_temp, "films")));

        var refused = await mcp.CallAsync("create_project", new() { ["folder"] = folder });

        Assert.True(refused.IsError);
        Assert.Contains("network path", McpHarness.Text(refused), StringComparison.Ordinal);
    }

    /// <summary>A folder with no project in it or below it.</summary>
    private string Server() => Directory.CreateDirectory(Path.Combine(_temp, "server")).FullName;

    private FakeMachine Machine(bool installed, string? smi)
    {
        var data = Path.Combine(_temp, "voice-data");
        Directory.CreateDirectory(data);

        if (installed)
            File.WriteAllText(Path.Combine(data, "server.json"), "{}");

        return new FakeMachine(HostOs.Windows)
        {
            Architecture = Architecture.X64,
            Variables = { [CuelineVoiceEngine.DataVariable] = data },
            Hardware = new VoiceHardware(32L << 30, 100_000_000_000, smi),
        };
    }
}
