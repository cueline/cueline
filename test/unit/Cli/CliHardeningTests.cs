using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Cli.Installers;

namespace Cueline.Tests;

public sealed class CliHardeningTests : IDisposable
{
    private readonly string root = Path.Combine(
        Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Why: a language the scaffold has no translation for got its sentence followed by
    /// "// translate", and the comma or bracket written after it on the same line was commented out —
    /// the new project did not compile. The mark must be a block comment, and every step must still
    /// end in its comma. (CI builds such a scaffold for real.)
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("web", null)]
    [InlineData("web", "https://shop.example.com")]
    [InlineData("desktop", null)]
    [InlineData("desktop", "notepad.exe")]
    public void An_untranslated_language_keeps_the_story_compilable(string target, string? start)
    {
        var folder = Folder($"ja-{target}-{start is null}");

        Init.Run(folder, target: target, start: start, languages: "en,pl,ja", output: TextWriter.Null);

        var story = File.ReadAllText(Path.Combine(folder, "Stories", "HowToGetStarted.cs"));
        var chain = story[story.IndexOf("Story() =>", StringComparison.Ordinal)..];

        Assert.Contains(".Cue(\"ja\", /* translate */ ", story);
        Assert.Contains(".Cue(\"pl\", ", story);
        Assert.DoesNotContain("//", chain);
        Assert.Contains("),\n", chain);
        Assert.EndsWith("];\n}\n", story);
        Assert.Equal(["en", "pl", "ja"], ProjectConfig.Load(folder).Languages);
    }

    /// <summary>
    /// Why: "cueline init -y" made a folder called "-y". Nothing starting with a dash is ever a folder.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(new[] { "-y" }, null)]
    [InlineData(new[] { "--yes", "my-tutorials" }, "my-tutorials")]
    [InlineData(new[] { "--framework", "nunit", "-y", "films" }, "films")]
    public void A_dash_is_never_a_folder(string[] arguments, string? folder)
        => Assert.Equal(folder, Arguments.Positional(arguments, "--framework"));

    /// <summary>
    /// Why: a project named like a package it references (Cueline, NUnit — NuGet ignores case) stops
    /// restore with a dependency cycle before anything compiles. Such a name gets "Tutorials" after it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("cueline", "CuelineTutorials")]
    [InlineData("nunit", "NunitTutorials")]
    [InlineData("cueline-films", "CuelineFilms")]
    public void A_project_never_takes_the_name_of_a_package_it_references(string folder, string expected)
    {
        var target = Folder(folder);

        Init.Run(target, output: TextWriter.Null);

        Assert.True(File.Exists(Path.Combine(target, $"{expected}.csproj")), expected);
    }

    /// <summary>
    /// Why: a path pasted from Explorer comes in quotes, and a program typed with them must not turn
    /// into a story that launches '"C:\Tools\My App.exe"' — nor may a start of nothing but spaces and
    /// quotes count as one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("app.exe", true)]
    [InlineData("  'app.exe' ", true)]
    [InlineData("\"C:\\Tools\\My App.exe\"", true)]
    [InlineData(" \"\" ", false)]
    public void Recognises_a_start_and_drops_quotes(string typed, bool started)
    {
        var options = new InitOptions { Target = FilmTarget.Desktop, Start = typed };

        Assert.Equal(started, options.HasStart);
        Assert.DoesNotContain('"', InitOptions.CleanStart(typed) ?? string.Empty);
    }

    /// <summary>
    /// Why: the wizard's azure, elevenlabs and google choices must give a cueline.json the built-in
    /// engines accept: doctor reports a missing key as a WARNING naming where it goes — exit 0, no fix
    /// to run — and never as an undefined engine.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_cloud_voice_from_the_wizard_is_a_built_in_engine_doctor_accepts()
    {
        var folder = Folder("cloud");
        var output = new StringWriter();
        var answers = string.Join('\n', "", "web", "", "", "en", "elevenlabs", "", "", "", "", "", "", "", "", "y");

        Init.Start(folder, null, null, null, yes: false, new Terminal(new StringReader(answers), output, interactive: true));

        var config = File.ReadAllText(Path.Combine(folder, ProjectConfig.FileName));

        Assert.Contains("elevenlabs needs a key. Cueline reads CUELINE_ELEVENLABS_API_KEY", output.ToString());
        Assert.Contains("CUELINE_ELEVENLABS_API_KEY", config);
        Assert.DoesNotContain("\"engines\"", config);

        var machine = new FakeMachine(HostOs.Windows) { Starting = { "ffmpeg", "ffprobe" } };
        var report = new StringWriter();
        var exit = await Doctor.RunAsync(folder, new Terminal(TextReader.Null, report, interactive: false), machine, fix: false);
        var text = report.ToString();

        Assert.DoesNotContain("no such engine", text);
        Assert.Contains(text.Split('\n'), l => l.StartsWith("elevenlabs", StringComparison.Ordinal) && (l.Contains("WARNING", StringComparison.Ordinal) || l.Contains("key found", StringComparison.Ordinal)));
        Assert.Equal(0, exit);
    }

    /// <summary>
    /// Why: a desktop project drives no browser. Installing Chromium for it wastes a download, so
    /// cueline install browsers says so and installs nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Installs_no_browser_for_a_desktop_project()
    {
        var folder = Folder("desk");

        Init.Run(folder, target: "desktop", output: TextWriter.Null);

        var machine = new FakeMachine(HostOs.Windows);
        var output = new StringWriter();

        Assert.Equal(0, await Browsers.InstallAsync(machine, folder, output));
        Assert.Empty(machine.Ran);
        Assert.Contains("drives no browser", output.ToString());
    }

    /// <summary>
    /// Why: without a build there is no Playwright version to match, and the tool's own driver carries
    /// only the Node.js of the machine it was built on. Where that Node.js is not, the answer is
    /// "run dotnet build first" — never a command that cannot start.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Without_a_build_or_a_usable_node_it_says_to_build_first()
    {
        var folder = Folder("unbuilt");
        // Linux on Arm: a platform none of the test machines is, so the Node.js in the test's own
        // Playwright driver (copied for the machine the tests were built on) is not one it can use.
        var machine = new FakeMachine(HostOs.Linux) { Architecture = System.Runtime.InteropServices.Architecture.Arm64 };

        var error = await Assert.ThrowsAsync<CuelineException>(() => Browsers.InstallAsync(machine, folder, new StringWriter()));

        Assert.Contains("dotnet build", error.Message);
        Assert.Empty(machine.Ran);
    }

    /// <summary>
    /// Why: Playwright marks a finished download with INSTALLATION_COMPLETE. A folder without it is an
    /// interrupted download and a browser that will not start, so it does not count as installed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void An_interrupted_download_is_not_an_installed_browser()
    {
        InstallTests.Driver(Path.Combine(root, "bin", "Debug", "net10.0"), "1.64.1", "1248");

        var store = Path.Combine(root, "store");

        Directory.CreateDirectory(Path.Combine(store, "chromium-1248"));
        Directory.CreateDirectory(Path.Combine(store, "chromium_headless_shell-1248"));

        var machine = new FakeMachine(HostOs.Linux) { Variables = { ["PLAYWRIGHT_BROWSERS_PATH"] = store } };
        var driver = Browsers.FindInProject(machine, root)!;

        Assert.False(Browsers.Installed(machine, driver));

        InstallTests.Installed(store, "1248");

        Assert.True(Browsers.Installed(machine, driver));
    }

    /// <summary>
    /// Why: the driver is read from build outputs only (bin/configuration/framework), the one built
    /// last — never from films, caches or copies elsewhere under the project, which may be of another
    /// Playwright version.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_the_driver_of_the_latest_build_and_nothing_outside_bin()
    {
        InstallTests.Driver(Path.Combine(root, "artifacts", "copy", "net10.0"), "9.9.9", "9999");
        InstallTests.Driver(Path.Combine(root, ".cueline", "cache", "x"), "9.9.8", "9998");

        var older = InstallTests.Driver(Path.Combine(root, "bin", "Debug", "net10.0"), "1.63.0", "1240");
        var newer = InstallTests.Driver(Path.Combine(root, "bin", "Release", "net10.0"), "1.64.1", "1248");

        File.SetLastWriteTimeUtc(Path.Combine(older, "Project.deps.json"), DateTime.UtcNow.AddHours(-1));
        File.SetLastWriteTimeUtc(Path.Combine(newer, "Project.deps.json"), DateTime.UtcNow);

        var driver = Browsers.FindInProject(new FakeMachine(HostOs.Linux), root)!;

        Assert.Equal("1.64.1", driver.Version);
        Assert.Equal("1248", driver.Revision);
    }

    /// <summary>
    /// Why: doctor --fix must never take a closed input for a yes. A script that pipes in fewer
    /// answers than there are installers gets the rest skipped, not run.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_end_of_the_input_is_a_no_to_every_installer()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """{ "languages": ["en"], "voices": { "en": { "engine": "piper", "voice": "en_US-amy-medium" } } }""");
        InstallTests.Driver(Path.Combine(root, "bin", "Debug", "net10.0"), "1.64.1", "1248");

        var machine = new FakeMachine(HostOs.MacOS)
        {
            OnPath = { ["brew"] = "/opt/homebrew/bin/brew" },
            Variables = { ["PLAYWRIGHT_BROWSERS_PATH"] = Path.Combine(root, "none") },
            Starting = { "piper" },
        };

        await Doctor.RunAsync(root, new Terminal(new StringReader(string.Empty), new StringWriter(), interactive: true), machine, fix: true);

        Assert.Empty(machine.Ran);
    }

    /// <summary>
    /// Why: right after winget installs ffmpeg, this terminal still has the old PATH. cueline install
    /// ffmpeg must say where ffmpeg is and to open a new terminal, like doctor — not "nothing to do",
    /// which leaves doctor still saying it is missing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Says_to_open_a_new_terminal_when_ffmpeg_is_installed_but_not_on_the_path()
    {
        var local = Path.Combine(root, "Local");
        var bin = Path.Combine(local, "Microsoft", "WinGet", "Packages", "Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe", "ffmpeg-9.0-full_build", "bin");

        Directory.CreateDirectory(bin);
        File.WriteAllText(Path.Combine(bin, "ffmpeg.exe"), string.Empty);

        var machine = new FakeMachine(HostOs.Windows) { OnPath = { ["winget"] = @"C:\winget.exe" }, Variables = { ["LOCALAPPDATA"] = local } };
        var output = new StringWriter();

        Assert.Equal(0, await Ffmpeg.InstallAsync(machine, output));
        Assert.Empty(machine.Ran);
        Assert.Contains("open a new terminal", output.ToString());
        Assert.DoesNotContain("Nothing to do", output.ToString());
    }

    private string Folder(string name)
    {
        var folder = Path.Combine(root, name);

        Directory.CreateDirectory(folder);

        return folder;
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}
