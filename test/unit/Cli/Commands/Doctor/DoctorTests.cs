using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

public sealed class DoctorTests : IDisposable
{
    private readonly string root = Path.Combine(
        Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Why: with films, cache, assets and scripts each movable in cueline.json, "where did my film
    /// go?" has to be answerable with one command. Doctor names every folder as resolved, how much the
    /// cache holds and how long it keeps things — and says when the speech cache is shared and
    /// therefore never pruned.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Names_every_folder_the_cache_size_and_the_retention()
    {
        var config = new ProjectConfig { CacheDirectory = "../team", Cache = new CacheEntry { RetentionDays = 14 } };
        var paths = ProjectPaths.For(root, config);

        Directory.CreateDirectory(paths.Work);
        File.WriteAllBytes(Path.Combine(paths.Work, "steps.json"), new byte[2048]);

        var lines = Doctor.Folders(paths, config.Cache);

        Assert.Contains(lines, l => l.StartsWith("films ", StringComparison.Ordinal) && l.Contains(paths.Films, StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("cache ", StringComparison.Ordinal) && l.Contains(paths.Cache, StringComparison.Ordinal) && l.Contains("1 file(s), 2 KB", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("speech ", StringComparison.Ordinal) && l.Contains("shared", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("assets ", StringComparison.Ordinal) && l.Contains(paths.Assets, StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("scripts ", StringComparison.Ordinal) && l.Contains(paths.Scripts, StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("retention ", StringComparison.Ordinal) && l.Contains("14 day(s)", StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: every other command finds the project by walking up to cueline.json; doctor used to look
    /// only in the folder it was typed in, and so reported defaults — the wrong voices, the wrong
    /// folders — from anywhere deeper. It must find the same project the rest of the tool does.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Finds_the_project_by_walking_up_like_every_other_command()
    {
        var deep = Path.Combine(root, "Stories", "Deeper");

        Directory.CreateDirectory(deep);
        File.WriteAllText(
            Path.Combine(root, ProjectConfig.FileName),
            """{ "languages": ["pl"], "voices": { "pl": { "engine": "piper", "voice": "pl.onnx" } } }""");

        using var output = new StringWriter();

        await Doctor.RunAsync(deep, output);

        var text = output.ToString();

        Assert.Contains(Path.Combine(root, ProjectConfig.FileName), text);
        Assert.Contains("languages        pl", text);
        Assert.Contains(Path.Combine(root, ".cueline", "cache"), text);
    }

    /// <summary>
    /// Why: doctor has to be shown fixing things, not just talked about. Every failed
    /// check names the exact command that fixes it — "run: cueline install ffmpeg" once for ffmpeg and
    /// ffprobe together, "run: cueline install browsers" for a project whose Playwright has no
    /// Chromium yet, how to get Piper — and the summary lists them again.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Names_the_command_that_fixes_every_failed_check()
    {
        var store = Project();
        var machine = new FakeMachine(HostOs.Windows) { Variables = { ["PLAYWRIGHT_BROWSERS_PATH"] = store } };
        var output = new StringWriter();

        var exit = await Doctor.RunAsync(root, new Cli.Terminal(TextReader.Null, output, interactive: false), machine, fix: false);
        var text = output.ToString();

        Assert.Equal(1, exit);
        Assert.Contains("ffmpeg           MISSING", text);
        Assert.Contains("ffprobe          MISSING", text);
        Assert.Contains("run: cueline install ffmpeg", text);
        Assert.Contains("browser          MISSING — Playwright 1.64.1 drives Chromium 1248", text);
        Assert.Contains("run: cueline install browsers", text);
        Assert.Contains("run: install Piper", text);
        Assert.Contains("3 thing(s) to sort out", text);
        Assert.Contains("cueline doctor --fix", text);
    }

    /// <summary>
    /// Why: --fix must never install anything without a person saying yes. Without a terminal to ask
    /// in (a pipe, CI) it reports and installs nothing; at a keyboard it runs each installer only
    /// after a yes.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Fixes_only_after_a_yes_and_never_without_a_keyboard()
    {
        var store = Project();
        var quiet = new FakeMachine(HostOs.MacOS) { OnPath = { ["brew"] = "/opt/homebrew/bin/brew" }, Variables = { ["PLAYWRIGHT_BROWSERS_PATH"] = store } };
        var asked = new FakeMachine(HostOs.MacOS) { OnPath = { ["brew"] = "/opt/homebrew/bin/brew" }, Variables = { ["PLAYWRIGHT_BROWSERS_PATH"] = store } };
        var reported = new StringWriter();

        await Doctor.RunAsync(root, new Cli.Terminal(new StringReader("y\ny\n"), reported, interactive: false), quiet, fix: true);
        await Doctor.RunAsync(root, new Cli.Terminal(new StringReader("y\nn\n"), new StringWriter(), interactive: true), asked, fix: true);

        Assert.Empty(quiet.Ran);
        Assert.Contains("--fix: nothing was installed", reported.ToString());
        Assert.Equal("brew", asked.Ran.Single().Program);
    }

    /// <summary>
    /// Why: right after winget installs ffmpeg, the terminal it ran in still has the old PATH. Doctor
    /// must say where ffmpeg already is and to open a new terminal — not to install it a second time.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Says_to_open_a_new_terminal_when_ffmpeg_is_installed_but_not_on_the_path()
    {
        var local = Path.Combine(root, "Local");
        var bin = Path.Combine(local, "Microsoft", "WinGet", "Packages", "Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe", "ffmpeg-9.0-full_build", "bin");

        Directory.CreateDirectory(bin);
        File.WriteAllText(Path.Combine(bin, "ffmpeg.exe"), string.Empty);
        File.WriteAllText(Path.Combine(bin, "ffprobe.exe"), string.Empty);

        var machine = new FakeMachine(HostOs.Windows) { Variables = { ["LOCALAPPDATA"] = local }, Starting = { "piper" } };
        var output = new StringWriter();

        await Doctor.RunAsync(root, new Cli.Terminal(TextReader.Null, output, interactive: false), machine, fix: false);

        var text = output.ToString();

        Assert.Contains($"installed at {Path.Combine(bin, "ffmpeg.exe")}, but not on this terminal's PATH", text);
        Assert.Contains("run: open a new terminal", text);
        Assert.DoesNotContain("cueline install ffmpeg", text);
    }

    /// <summary>A built web project with no browser yet: its configuration, and Playwright's driver in bin.</summary>
    private string Project()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """{ "languages": ["en"], "voices": { "en": { "engine": "piper", "voice": "en.onnx" } } }""");
        InstallTests.Driver(Path.Combine(root, "bin", "Debug", "net10.0"), "1.64.1", "1248");

        return Path.Combine(root, "no-browsers-here");
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}
