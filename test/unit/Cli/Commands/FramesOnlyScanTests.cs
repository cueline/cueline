using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary><c>--frames-only</c> scans the words of the guide it writes.</summary>
[Collection(ConsoleCollection.Name)]
public sealed class FramesOnlyScanTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public FramesOnlyScanTests() => Directory.CreateDirectory(_temp);

    public void Dispose() => _temp.Dispose();

    /// <summary>
    /// Why: a guide made without a film would be published with a secret in its text.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Under_fail_a_secret_in_the_guides_text_deletes_the_guide()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The stand-in for the story is a batch file.");
        string root = _temp;
        File.WriteAllText(Path.Combine(root, "cueline.json"), """
            { "languages": ["en"], "test": { "command": ".\\story.cmd" }, "paths": { "films": "films" },
              "encoding": { "secretScan": { "mode": "fail" } } }
            """);
        File.WriteAllText(Path.Combine(root, "steps.json"), """
            { "cueline": "0.1", "slug": "a-note", "order": 1, "skipUntilStep": 0, "perLanguage": false, "languages": ["en"],
              "titles": { "en": "A note" },
              "steps": [ { "n": 1, "kind": "action", "lines": { "en": { "cues": ["Write to jane.doe@contoso-demo.net."] } } } ] }
            """);
        File.WriteAllText(Path.Combine(root, "stills.json"), """{ "cueline": "0.1", "steps": [ { "n": 1 } ] }""");
        File.WriteAllText(Path.Combine(root, "story.cmd"), "@copy /y \"%CUELINE_PROJECT%\\*s.json\" \"%CUELINE_OUT%\\\" >nul\r\n");

        using var console = new ConsoleCapture(root);

        var thrown = await Assert.ThrowsAsync<RenderException>(() => Cli.Commands.Render.RunAsync(
            Workspace.ForProject(root), "a-note", null, silent: false, measure: false, framesOnly: true, flavours: [],
            isolated: false, formats: null, variant: null, new FakeMachine(HostOs.Windows)));

        Assert.Contains("The guide's text may show secrets", thrown.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(Path.Combine(root, "films"), "*.md", SearchOption.AllDirectories));
    }
}
