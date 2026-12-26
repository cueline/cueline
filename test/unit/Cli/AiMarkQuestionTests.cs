using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Cli.Mcp;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>Whether a film says its narration is AI-generated is asked of its creator.</summary>
public sealed class AiMarkQuestionTests : IDisposable
{
    private const string Question = "Mark in the film that its narration is AI-generated?";

    private readonly TempFolder _temp = new();

    public AiMarkQuestionTests() => Directory.CreateDirectory(_temp);

    public void Dispose() => _temp.Dispose();

    [Theory]
    [InlineData("", "true")]
    [InlineData("y", "true")]
    [InlineData("n", "false")]
    public void The_wizard_asks_and_writes_the_answer(string answer, string written)
    {
        var folder = _temp.Folder("shop");
        var output = new StringWriter();

        var exit = Init.Start(folder, null, null, null, yes: false, new Terminal(new Keyboard(output, answer), output, interactive: true));

        Assert.Equal(0, exit);
        Assert.Contains(Question, output.ToString(), StringComparison.Ordinal);
        Assert.Contains(
            $"\"markAiNarration\": {written}",
            File.ReadAllText(Directory.GetFiles(folder, "cueline.json", SearchOption.AllDirectories).Single()),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "true")]
    [InlineData(false, "false")]
    [InlineData(null, null)]
    public async Task Create_project_writes_what_the_agent_was_told(bool? answer, string? written)
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.BeginnerOptions(_temp, films: Path.Combine(_temp, "films")));

        var made = await mcp.CallAsync("create_project", answer is null ? [] : new() { ["markAiNarration"] = answer });

        Assert.False(made.IsError ?? false, McpHarness.Text(made));
        var config = File.ReadAllText(Path.Combine(_temp, "films", "cueline.json"));

        if (written is null)
            Assert.DoesNotContain("markAiNarration", config, StringComparison.Ordinal);
        else
            Assert.Contains($"\"markAiNarration\": {written}", config, StringComparison.Ordinal);
    }

    /// <summary>Why: a film joined out of several says who read its pieces, when it is to be marked at all.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_joined_film_carries_the_narrators_it_is_given(bool marked)
    {
        await FfmpegFilm.RequireAsync();
        var piece = await FfmpegFilm.DrawAsync(
            _temp, "piece.mp4", "color=c=black:s=320x180:r=30:d=1[out0];sine=sample_rate=48000:duration=1[out1]", audio: true);
        Cueline.Artifacts.VoiceNarrator[] narrators = marked ? [new("piper", "a"), new("azure", "b")] : [];

        var film = await new Compilation(new CutOptions { Narrators = narrators })
            .JoinAsync([new(piece, 0, 1000), new(piece, 0, 1000)], Path.Combine(_temp, "joined.mp4"));

        Assert.Equal(narrators, await new FilmProbe().NarratorsAsync(film, TestContext.Current.CancellationToken));
    }

    /// <summary>Enter at every question, but the given answer to the one about the AI mark.</summary>
    private sealed class Keyboard(StringWriter said, string answer) : TextReader
    {
        private int _seen;

        public override string ReadLine()
        {
            var fresh = said.ToString()[_seen..];
            _seen = said.ToString().Length;

            if (fresh.Contains(Question, StringComparison.Ordinal))
                return answer;

            return fresh.Contains("Write", StringComparison.Ordinal) && fresh.Contains("[y/N]", StringComparison.Ordinal) ? "y" : string.Empty;
        }
    }
}
