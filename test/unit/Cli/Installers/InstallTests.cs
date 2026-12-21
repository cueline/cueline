using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Cli.Installers;

namespace Cueline.Tests;

public sealed class InstallTests : IDisposable
{
    private readonly string root = Path.Combine(
        Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Why: an ffmpeg installer is wanted instead of "ffmpeg is needed". It has to use the
    /// package manager each system already has — winget's Gyan.FFmpeg on Windows, Homebrew on macOS —
    /// and on Linux, where that needs root, only say what to type: a tool that runs sudo by itself is
    /// not one to trust.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Installs_ffmpeg_with_the_package_manager_each_system_has()
    {
        var windows = new FakeMachine(HostOs.Windows) { OnPath = { ["winget"] = @"C:\winget.exe" } };
        var mac = new FakeMachine(HostOs.MacOS) { OnPath = { ["brew"] = "/opt/homebrew/bin/brew" } };

        Assert.Equal(
            "winget install --id Gyan.FFmpeg --exact --source winget --accept-package-agreements --accept-source-agreements",
            Ffmpeg.Plan(windows).CommandLine);
        Assert.Equal("brew install ffmpeg", Ffmpeg.Plan(mac).CommandLine);

        var linux = Ffmpeg.Plan(new FakeMachine(HostOs.Linux));

        Assert.Null(linux.Program);
        Assert.Contains("sudo apt-get install ffmpeg", linux.Manual);

        var bare = Ffmpeg.Plan(new FakeMachine(HostOs.Windows));

        Assert.Null(bare.Program);
        Assert.Contains("gyan.dev", bare.Manual);
    }

    /// <summary>
    /// Why: installing what is already there wastes minutes and can replace a build someone chose.
    /// When ffmpeg is found the installer runs nothing and says where it is — people need to be
    /// shown where ffmpeg lies.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Runs_nothing_when_ffmpeg_is_already_there_and_says_where()
    {
        var machine = new FakeMachine(HostOs.Windows)
        {
            OnPath = { ["winget"] = @"C:\winget.exe", ["ffmpeg"] = @"C:\tools\ffmpeg\bin\ffmpeg.exe" },
        };
        var output = new StringWriter();

        var exit = await Ffmpeg.InstallAsync(machine, output);

        Assert.Equal(0, exit);
        Assert.Empty(machine.Ran);
        Assert.Contains(@"ffmpeg is already installed: C:\tools\ffmpeg\bin\ffmpeg.exe", output.ToString());
    }

    /// <summary>
    /// Why: winget adds ffmpeg to the PATH of terminals opened afterwards, not of the one it ran in.
    /// Without looking where winget puts it, every check right after an install would say "missing"
    /// and send people to install it again.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Finds_ffmpeg_where_winget_put_it_when_the_path_is_old()
    {
        var local = Path.Combine(root, "Local");
        var bin = Path.Combine(local, "Microsoft", "WinGet", "Packages", "Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe", "ffmpeg-9.0-full_build", "bin");

        Directory.CreateDirectory(bin);
        File.WriteAllText(Path.Combine(bin, "ffmpeg.exe"), string.Empty);

        var machine = new FakeMachine(HostOs.Windows) { Variables = { ["LOCALAPPDATA"] = local } };

        Assert.Equal(Path.Combine(bin, "ffmpeg.exe"), Ffmpeg.Locate(machine));
    }

    /// <summary>
    /// Why: an installer that runs has to run the command it printed, and --dry-run has to print it
    /// and run nothing — that is how a person checks what it would do before letting it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Runs_the_command_it_prints_and_nothing_on_a_dry_run()
    {
        var dry = new FakeMachine(HostOs.MacOS) { OnPath = { ["brew"] = "/opt/homebrew/bin/brew" } };
        var real = new FakeMachine(HostOs.MacOS) { OnPath = { ["brew"] = "/opt/homebrew/bin/brew" } };
        var output = new StringWriter();

        await Install.RunAsync("ffmpeg", dryRun: true, dry, root, output);
        await Install.RunAsync("ffmpeg", dryRun: false, real, root, new StringWriter());

        Assert.Empty(dry.Ran);
        Assert.Contains("brew install ffmpeg", output.ToString());
        Assert.Contains("--dry-run: nothing was run.", output.ToString());
        Assert.Equal("brew", real.Ran.Single().Program);
        Assert.Equal(["install", "ffmpeg"], real.Ran.Single().Arguments);
    }

    /// <summary>
    /// Why: a user could not tell whether "some magic playwright.ps1" was ours, or what installing a
    /// browser means. cueline install browsers must install the Chromium build of the project's own
    /// Playwright version — read from the project's build — with the Node.js inside that driver, and
    /// say in plain words what it downloads and where.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Installs_the_chromium_of_the_projects_own_playwright_and_says_what_and_where()
    {
        var output = Driver(Path.Combine(root, "bin", "Debug", "net10.0"), "1.64.1", "1248");
        var store = Path.Combine(root, "browsers");

        Directory.CreateDirectory(Path.Combine(output, ".playwright", "node", "linux-x64"));
        File.WriteAllText(Path.Combine(output, ".playwright", "node", "linux-x64", "node"), string.Empty);
        var machine = new FakeMachine(HostOs.Linux) { Variables = { ["PLAYWRIGHT_BROWSERS_PATH"] = store } };
        var said = new StringWriter();

        var exit = await Browsers.InstallAsync(machine, root, said);
        var (program, arguments) = machine.Ran.Single();
        var text = said.ToString();

        Assert.Equal(0, exit);
        Assert.Equal(Path.Combine(output, ".playwright", "node", "linux-x64", "node"), program);
        Assert.Equal([Path.Combine(output, ".playwright", "package", "cli.js"), "install", "chromium"], arguments);
        Assert.Contains("matches Playwright 1.64.1", text);
        Assert.Contains(store, text);
        Assert.Contains("not the Chrome or Edge you browse with", text);
    }

    /// <summary>
    /// Why: the browser is installed once per Playwright version, in a shared folder. When the
    /// project's build already has its Chromium build (and the headless shell beside it), installing
    /// runs nothing; PLAYWRIGHT_BROWSERS_PATH moves the folder, as it does for Playwright itself.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Runs_nothing_when_the_projects_chromium_is_already_there()
    {
        Driver(Path.Combine(root, "bin", "Release", "net10.0"), "1.64.1", "1248");

        var store = Path.Combine(root, "store");

        Installed(store, "1248");

        var machine = new FakeMachine(HostOs.Windows) { Variables = { ["PLAYWRIGHT_BROWSERS_PATH"] = store } };
        var driver = Browsers.FindInProject(machine, root)!;

        Assert.True(Browsers.Installed(machine, driver));
        Assert.Equal(0, await Browsers.InstallAsync(machine, root, new StringWriter()));
        Assert.Empty(machine.Ran);
        Assert.Equal(
            Path.Combine(root, "Local", "ms-playwright"),
            Browsers.Store(new FakeMachine(HostOs.Windows) { Variables = { ["LOCALAPPDATA"] = Path.Combine(root, "Local") } }, driver));
    }

    /// <summary>
    /// Why: a misspelt thing to install must say what can be installed, not crash or do nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Says_what_it_can_install_when_asked_for_something_else()
    {
        var error = await Assert.ThrowsAsync<CuelineException>(
            () => Install.RunAsync("node", dryRun: true, new FakeMachine(HostOs.Windows), root, new StringWriter()));

        Assert.Contains("ffmpeg", error.Message);
        Assert.Contains("browsers", error.Message);
    }

    /// <summary>What a finished Playwright install leaves: both folders, each with its completion mark.</summary>
    internal static void Installed(string store, string revision)
    {
        foreach (var folder in new[] { $"chromium-{revision}", $"chromium_headless_shell-{revision}" })
        {
            Directory.CreateDirectory(Path.Combine(store, folder));
            File.WriteAllText(Path.Combine(store, folder, "INSTALLATION_COMPLETE"), string.Empty);
        }
    }

    /// <summary>Lays down what a build leaves of Playwright's driver: the version and the browser list.</summary>
    internal static string Driver(string folder, string version, string revision)
    {
        var package = Path.Combine(folder, ".playwright", "package");

        Directory.CreateDirectory(package);
        File.WriteAllText(Path.Combine(folder, "Microsoft.Playwright.dll"), string.Empty);
        File.WriteAllText(Path.Combine(folder, "Project.deps.json"), "{}");
        File.WriteAllText(Path.Combine(package, "package.json"), $$"""{ "name": "playwright-core", "version": "{{version}}" }""");
        File.WriteAllText(Path.Combine(package, "browsers.json"), $$"""
            { "browsers": [
              { "name": "chromium", "revision": "{{revision}}", "browserVersion": "156.0.8078.4" },
              { "name": "firefox", "revision": "1555" }
            ] }
            """);

        return folder;
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}
