using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The display's scale before a desktop story records on this desktop: <c>cueline doctor</c> and the
/// check before <c>cueline render</c>, from what a <see cref="FakeMachine"/> says.
/// </summary>
public sealed class DisplayScaleTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public DisplayScaleTests() => Directory.CreateDirectory(root);

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Why: the size of a desktop story's picture follows the display's scale, so a desktop story
    /// recorded on this desktop at anything but 100 % is a problem doctor names with its fix — set
    /// 100 %, or record in the Sandbox. Not for a browser story, not for a project that records in the
    /// Sandbox, whose desktop is its own, and never guessed when Windows does not say.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Doctor_names_a_scale_other_than_100_for_a_desktop_story_recorded_here()
    {
        var scaled = Readiness(150);

        var (problem, isProblem) = Doctor.DisplayScale(scaled, desktop: true, isolated: false);
        Assert.True(isProblem);
        Assert.StartsWith("scale            PROBLEM — ", problem, StringComparison.Ordinal);
        Assert.Contains("150 %", problem, StringComparison.Ordinal);
        Assert.Contains("--isolated", Doctor.FixScale, StringComparison.Ordinal);
        Assert.Contains("100 %", Doctor.FixScale, StringComparison.Ordinal);

        Assert.False(Doctor.DisplayScale(scaled, desktop: true, isolated: true).Problem);
        Assert.False(Doctor.DisplayScale(scaled, desktop: false, isolated: false).Problem);
        Assert.False(Doctor.DisplayScale(Readiness(100), desktop: true, isolated: false).Problem);

        var (unknown, unknownIsProblem) = Doctor.DisplayScale(Readiness(null), desktop: true, isolated: false);
        Assert.False(unknownIsProblem);
        Assert.Contains("unknown", unknown, StringComparison.Ordinal);

        // The display a desktop story records on is the primary one.
        var secondaryScaled = new DesktopReadiness(true, null, [], [], null,
            [new DisplayInfo(1920, 0, 2560, 1440, 150, Primary: false), new DisplayInfo(0, 0, 1920, 1080, 100, Primary: true)]);
        Assert.Null(Doctor.ScaleProblem(secondaryScaled));
    }

    /// <summary>
    /// Why: a desktop render that worked before this check existed must keep working. At a scale other
    /// than 100 % a desktop story recorded on this desktop gets a warning with the fix, printed before
    /// anything is said or recorded — never a blocker — unless the project opts in with
    /// "desktop.requireScale100", which makes it one. A browser story, a recording in Windows Sandbox
    /// and a display at 100 % get neither.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Render_warns_about_a_scale_other_than_100_and_refuses_only_when_the_project_asks()
    {
        var desktop = Workspace(desktop: true);
        var browser = Workspace(desktop: false);
        var strict = Workspace(desktop: true, config: """{ "desktop": { "requireScale100": true } }""");
        var machine = Machine(125);
        var run = new Precheck.Run(FramesOnly: false, Silent: true, Language: null, Socials: false);

        // As before the check: nothing blocks, and the render is told what to fix.
        Assert.Empty(await Precheck.BlockersAsync(desktop, machine, run));

        var said = new StringWriter();
        await Precheck.EnsureAsync(desktop, machine, run, said);
        Assert.Contains("scale      WARNING — ", said.ToString(), StringComparison.Ordinal);
        Assert.Contains("scaled to 125 %", said.ToString(), StringComparison.Ordinal);
        Assert.Contains(Doctor.FixScale, said.ToString(), StringComparison.Ordinal);

        // A frames-only run lays the application out at the same scale: it is warned too.
        Assert.NotNull(Precheck.ScaleWarning(desktop, machine, run with { FramesOnly = true }));

        Assert.Null(Precheck.ScaleWarning(desktop, machine, run with { Isolated = true }));
        Assert.Null(Precheck.ScaleWarning(browser, machine, run));
        Assert.Null(Precheck.ScaleWarning(desktop, Machine(100), run));

        // Opted in: a blocker naming the key and the fix, and no warning on top of it.
        var blockers = await Precheck.BlockersAsync(strict, machine, run);
        Assert.Contains(blockers, b => b.Contains("scaled to 125 %", StringComparison.Ordinal)
            && b.Contains("desktop.requireScale100", StringComparison.Ordinal)
            && b.Contains(Doctor.FixScale, StringComparison.Ordinal));
        Assert.Null(Precheck.ScaleWarning(strict, machine, run));
        await Assert.ThrowsAsync<RenderException>(() => Precheck.EnsureAsync(strict, machine, run, TextWriter.Null));

        Assert.Empty(await Precheck.BlockersAsync(strict, machine, run with { Isolated = true }));
        Assert.Empty(await Precheck.BlockersAsync(strict, Machine(100), run));
    }

    /// <summary>
    /// Why: doctor names a scale other than 100 % for a desktop project as a PROBLEM with its fix, but
    /// counts it among the things to sort out — and so fails its exit code — only when the project
    /// makes it a blocker with "desktop.requireScale100". Otherwise a script that runs doctor before
    /// rendering would stop on a machine whose render still goes ahead.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Doctor_counts_the_scale_only_when_the_project_requires_100()
    {
        var voices = """ "languages": ["en"], "voices": { "en": { "engine": "elevenlabs", "voice": "Rachel" } } """;
        var lenient = Workspace(desktop: true, config: "{" + voices + "}", name: "lenient");
        var strict = Workspace(desktop: true, config: "{" + voices + """, "desktop": { "requireScale100": true } }""", name: "strict");

        var (lenientExit, lenientSaid) = await DoctorAsync(lenient.Root);
        var (strictExit, strictSaid) = await DoctorAsync(strict.Root);

        Assert.Contains("scale            PROBLEM — ", lenientSaid, StringComparison.Ordinal);
        Assert.Contains("run: " + Doctor.FixScale, lenientSaid, StringComparison.Ordinal);
        Assert.DoesNotContain(Lines(lenientSaid), l => l == "  " + Doctor.FixScale);
        Assert.Equal(0, lenientExit);

        Assert.Contains("scale            PROBLEM — ", strictSaid, StringComparison.Ordinal);
        Assert.Contains(Lines(strictSaid), l => l == "  " + Doctor.FixScale);
        Assert.Equal(1, strictExit);

        static async Task<(int Exit, string Said)> DoctorAsync(string root)
        {
            var machine = Machine(150);
            var report = new StringWriter();
            var exit = await Doctor.RunAsync(root, new Terminal(TextReader.Null, report, interactive: false), machine, fix: false);

            return (exit, report.ToString());
        }

        static string[] Lines(string text) => text.ReplaceLineEndings("\n").Split('\n');
    }

    private static DesktopReadiness Readiness(int? scale)
        => new(true, null, [], [], null, [new DisplayInfo(0, 0, 1920, 1080, scale, Primary: true)]);

    private static FakeMachine Machine(int scale)
    {
        var machine = new FakeMachine(HostOs.Windows) { DesktopState = Readiness(scale) };

        machine.Starting.Add("ffmpeg");
        machine.Starting.Add("ffprobe");

        return machine;
    }

    private Workspace Workspace(bool desktop, string config = "{}", string? name = null)
    {
        var project = Directory.CreateDirectory(Path.Combine(root, name ?? (desktop ? "desktop" : "browser") + (config == "{}" ? string.Empty : "-strict"))).FullName;
        var output = Directory.CreateDirectory(Path.Combine(project, "bin", "Debug", "net10.0-windows")).FullName;
        var assembly = Path.Combine(output, "Stories.dll");

        File.WriteAllText(Path.Combine(project, ProjectConfig.FileName), config);

        if (desktop)
            File.WriteAllText(Path.Combine(output, "Cueline.Desktop.dll"), "MZ");

        var loaded = ProjectConfig.Load(project);

        return new Workspace(project, loaded, ProjectPaths.For(project, loaded), null, assembly);
    }
}
