using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

public sealed class RequiresTests : IDisposable
{
    private readonly string root = Path.Combine(
        Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Why: Windows names a font "Inter Bold (TrueType)" or "Cambria &amp; Cambria Math (TrueType)",
    /// a font folder holds "InterVariable.ttf", fontconfig prints "DejaVu Sans,DejaVu Sans Condensed".
    /// "requires.fonts" says the family, "Inter", and must be found in every one of those shapes — and
    /// a family that is not there must be said to be missing, once, as it was written.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_required_font_is_found_by_its_family_in_every_shape_a_system_names_it()
    {
        IReadOnlyList<string> installed =
        [
            .. InstalledFonts.FromRegistryName("Cambria & Cambria Math (TrueType)"),
            .. InstalledFonts.FromRegistryName("Inter Bold (TrueType)"),
            "JetBrainsMono-Regular",
            .. InstalledFonts.FromFontConfig("DejaVu Sans,DejaVu Sans Condensed\nNoto Serif\n"),
        ];

        Assert.Equal(["Cambria", "Cambria Math"], InstalledFonts.FromRegistryName("Cambria & Cambria Math (TrueType)"));
        Assert.Empty(InstalledFonts.Missing(["Inter", "cambria math", "JetBrains Mono", "DejaVu Sans", "Noto Serif"], installed));
        Assert.Equal(["Roboto"], InstalledFonts.Missing(["Roboto", "Inter", "roboto", " "], installed));
    }

    /// <summary>
    /// Why: a font the project's pages and cards are drawn in fails nothing when it is missing — the
    /// browser draws in a fallback face and the film comes out wrong. Doctor names each required font
    /// as found or missing, with the fix, and a missing one is a thing to sort out (exit 1).
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Doctor_says_which_required_fonts_this_machine_has()
    {
        Project("""{ "languages": ["en"], "voices": { "en": { "engine": "piper", "voice": "en.onnx" } }, "requires": { "fonts": ["Inter", "Roboto"] } }""");
        var machine = Ready(fonts: ["Inter Bold (TrueType)"]);
        var output = new StringWriter();

        var exit = await Doctor.RunAsync(root, new Cli.Terminal(TextReader.Null, output, interactive: false), machine, fix: false);
        var text = output.ToString();

        Assert.Equal(1, exit);
        Assert.Contains("font             Inter  found", text);
        Assert.Contains("font             MISSING — \"Roboto\"", text);
        Assert.Contains($"run: {Doctor.FixFont("Roboto")}", text);
    }

    /// <summary>
    /// Why: a project that requires no font must see doctor exactly as before — no font line, nothing
    /// asked of the machine — and a machine that cannot say which fonts it has is not made to look as
    /// if it lacked them.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Doctor_says_nothing_of_fonts_when_none_are_required_and_guesses_none_it_cannot_ask()
    {
        Project("""{ "languages": ["en"], "voices": { "en": { "engine": "piper", "voice": "en.onnx" } } }""");
        var none = new StringWriter();

        await Doctor.RunAsync(root, new Cli.Terminal(TextReader.Null, none, interactive: false), Ready(fonts: []), fix: false);

        Assert.DoesNotContain(none.ToString().Split('\n'), l => l.StartsWith("font", StringComparison.Ordinal));

        Project("""{ "languages": ["en"], "voices": { "en": { "engine": "piper", "voice": "en.onnx" } }, "requires": { "fonts": ["Inter"] } }""");
        var unknown = new StringWriter();

        await Doctor.RunAsync(root, new Cli.Terminal(TextReader.Null, unknown, interactive: false), Ready(fonts: null), fix: false);

        Assert.Contains("fonts            not checked", unknown.ToString());
        Assert.DoesNotContain("MISSING", unknown.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a mistake in "lines" or "variants" — here a variant changing a key read while recording —
    /// stops only the film that reaches it; doctor says every one of them at once, as a thing to sort out.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Doctor_names_every_problem_of_the_lines_and_variants()
    {
        Project("""{ "languages": ["en"], "voices": { "en": { "engine": "piper", "voice": "en.onnx" } }, "variants": { "short": { "capture": { "width": 800 } } } }""");
        var output = new StringWriter();

        var exit = await Doctor.RunAsync(root, new Cli.Terminal(TextReader.Null, output, interactive: false), Ready(fonts: []), fix: false);
        var text = output.ToString();

        Assert.Equal(1, exit);
        Assert.Contains("setting          PROBLEM — ", text);
        Assert.Contains("\"short\"", text);
        Assert.Contains($"run: {Doctor.FixConfig}", text);
    }

    /// <summary>
    /// Why: render runs doctor's checks itself and refuses before anything is said or recorded — a
    /// film started without its font is paid for in speech and minutes of recording and then looks
    /// wrong. The story's own command must not even be run, and the error names what is missing and
    /// how to fix it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Render_refuses_a_machine_without_a_required_font_and_records_nothing()
    {
        Project("""
            {
              "languages": ["en"],
              "voices": { "en": { "engine": "piper", "voice": "en.onnx" } },
              "test": { "command": "echo played> played.txt" },
              "requires": { "fonts": ["Inter"] }
            }
            """);
        var workspace = Workspace.ForProject(root);

        var refused = await Assert.ThrowsAsync<RenderException>(() => Cli.Commands.Render.RunAsync(
            workspace, "writing-a-note", null, silent: false, measure: true, framesOnly: false, flavours: [],
            isolated: false, formats: null, variant: null, Ready(fonts: ["Roboto"])));

        Assert.Contains("nothing was said or recorded", refused.Message, StringComparison.Ordinal);
        Assert.Contains("\"Inter\"", refused.Message, StringComparison.Ordinal);
        Assert.Contains(Doctor.FixFont("Inter"), refused.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(root, "played.txt")));
        Assert.False(Directory.Exists(workspace.ArtifactsFor("writing-a-note")));
        Assert.False(Directory.Exists(workspace.Paths.Films));
    }

    /// <summary>
    /// Why: only what would really stop the film may stop a render. A project with no "requires" on a
    /// machine with ffmpeg renders as before; a missing ffmpeg blocks a film, never a frames-only guide
    /// (which needs none); and a missing speech key is no blocker, because a film whose every sentence
    /// is cached needs none.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Render_is_stopped_only_by_what_would_stop_the_film()
    {
        Project("""
            {
              "languages": ["en"],
              "voices": { "en": { "engine": "azure", "voice": "en-US-AvaNeural" } },
              "secretsId": "cueline-tests-no-such-secrets",
              "test": { "command": "echo played> played.txt" }
            }
            """);
        var workspace = Workspace.ForProject(root);
        var film = new Precheck.Run(FramesOnly: false, Silent: false, Language: null, Socials: false);

        Assert.Empty(await Precheck.BlockersAsync(workspace, Ready(fonts: null), film));
        await Precheck.EnsureAsync(workspace, Ready(fonts: null), film, new StringWriter());

        var bare = new FakeMachine(HostOs.Windows);
        var blockers = await Precheck.BlockersAsync(workspace, bare, film);

        Assert.Equal(2, blockers.Count);
        Assert.All(blockers, b => Assert.Contains($"run: {Doctor.InstallFfmpeg}", b, StringComparison.Ordinal));
        Assert.Empty(await Precheck.BlockersAsync(workspace, bare, film with { FramesOnly = true }));
    }

    /// <summary>
    /// Why: in an AI assistant's sandbox the registry may not be read. Doctor then says the fonts are
    /// unknown — not missing — goes on with every later section, and gives the advice once.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Doctor_warns_of_fonts_it_was_refused_and_goes_on()
    {
        Project("""{ "languages": ["en"], "voices": { "en": { "engine": "piper", "voice": "en.onnx" } }, "requires": { "fonts": ["Inter"] } }""");
        var output = new StringWriter();

        await Doctor.RunAsync(root, new Cli.Terminal(TextReader.Null, output, interactive: false), Refused(), fix: false);

        var text = output.ToString();
        var lines = text.ReplaceLineEndings("\n").Split('\n');

        Assert.Contains($"fonts            {Doctor.ReadBlocked} (Inter required)", lines);
        Assert.DoesNotContain("MISSING", text, StringComparison.Ordinal);
        Assert.Contains(lines, l => l.StartsWith("films ", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("desktop ", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("isolated ", StringComparison.Ordinal));
        Assert.Single(lines, l => l.Contains(Doctor.BlockedHint, StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: with every Windows setting refused nothing is known to be missing: each refused check is a
    /// warning, the advice is said once however many there were, and the exit code stays 0.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Doctor_with_everything_refused_warns_of_each_once_and_exits_with_success()
    {
        Project("""{ "languages": ["en"], "voices": { "en": { "engine": "piper", "voice": "en.onnx" } }, "requires": { "fonts": ["Inter"] } }""");
        var machine = new FakeMachine(HostOs.Windows)
        {
            Starting = { "ffmpeg", "ffprobe", "piper" },
            FontReadRefused = true,
            DesktopState = new DesktopReadiness(null, null, [], [], null, [])
            {
                DoNotDisturbBlocked = true,
                NotificationsBlocked = true,
                ProgramsBlocked = true,
                GameBarBlocked = true,
            },
            SandboxState = new Cli.Sandbox.SandboxReadiness(null, Cli.Sandbox.SandboxFeature.Unknown, null, null, null) { EditionBlocked = true },
        };
        var output = new StringWriter();

        var exit = await Doctor.RunAsync(root, new Cli.Terminal(TextReader.Null, output, interactive: false), machine, fix: false);
        var lines = output.ToString().ReplaceLineEndings("\n").Split('\n');

        Assert.Equal(0, exit);

        foreach (var check in new[] { "fonts ", "do not disturb ", "notifications ", "recorders ", "game bar ", "edition " })
            Assert.Contains("WARNING", Assert.Single(lines, l => l.StartsWith(check, StringComparison.Ordinal)), StringComparison.Ordinal);

        Assert.Single(lines, l => l.Contains(Doctor.BlockedHint, StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: the advice about a sandbox is for a refused read only. A machine that simply cannot say which
    /// fonts it has keeps "not checked", and no one is told to leave a sandbox.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Doctor_gives_no_sandbox_advice_when_nothing_was_refused()
    {
        Project("""{ "languages": ["en"], "voices": { "en": { "engine": "piper", "voice": "en.onnx" } }, "requires": { "fonts": ["Inter"] } }""");
        var output = new StringWriter();

        await Doctor.RunAsync(root, new Cli.Terminal(TextReader.Null, output, interactive: false), Ready(fonts: null), fix: false);

        var text = output.ToString();

        Assert.Contains("fonts            not checked", text, StringComparison.Ordinal);
        Assert.DoesNotContain(Doctor.BlockedHint, text, StringComparison.Ordinal);
        Assert.DoesNotContain("was blocked", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a refused font read must not stop a render — it goes on and says the fonts were not checked.
    /// A project that requires no font hears nothing of it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Render_goes_on_with_a_warning_when_reading_fonts_was_refused()
    {
        var film = new Precheck.Run(FramesOnly: false, Silent: true, Language: null, Socials: false);

        Project("""{ "languages": ["en"], "voices": { "en": { "engine": "piper", "voice": "en.onnx" } }, "test": { "command": "echo played" }, "requires": { "fonts": ["Inter"] } }""");
        var required = new StringWriter();

        await Precheck.EnsureAsync(Workspace.ForProject(root), Refused(), film, required);

        Assert.Contains("\"requires.fonts\" not checked", required.ToString(), StringComparison.Ordinal);
        Assert.Contains(Doctor.BlockedHint, required.ToString(), StringComparison.Ordinal);

        Project("""{ "languages": ["en"], "voices": { "en": { "engine": "piper", "voice": "en.onnx" } }, "test": { "command": "echo played" } }""");
        var none = new StringWriter();

        await Precheck.EnsureAsync(Workspace.ForProject(root), Refused(), film, none);

        Assert.Empty(none.ToString());
    }

    /// <summary>A machine with ffmpeg and ffprobe that may not read which fonts it has.</summary>
    private static FakeMachine Refused()
        => new(HostOs.Windows) { Starting = { "ffmpeg", "ffprobe", "piper" }, FontReadRefused = true };

    /// <summary>A machine with ffmpeg and ffprobe, and the fonts given (<c>null</c>: it cannot be asked).</summary>
    private static FakeMachine Ready(List<string>? fonts)
        => new(HostOs.Windows) { Starting = { "ffmpeg", "ffprobe", "piper" }, InstalledFonts = fonts };

    private void Project(string json)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), json);
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}
