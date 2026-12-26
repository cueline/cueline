using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Cli.Installers;

namespace Cueline.Tests;

/// <summary>Doctor's "browser start" line, from what a machine says happened; no browser is started.</summary>
[Collection(ConsoleCollection.Name)]
public sealed class DoctorBrowserStartTests : IDisposable
{
    private const string Ok = "browser start    OK — started and closed again";

    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Why: each kind of project has its browser opened by its own engine, from the folder that holds
    /// it — the .NET build, or the project's playwright-core — and a browser that starts leaves
    /// nothing to sort out.
    /// </summary>
    [Theory]
    [InlineData(nameof(BrowserEngine.Playwright))]
    [InlineData(nameof(BrowserEngine.Selenium))]
    [InlineData(nameof(BrowserEngine.Node))]
    public async Task Starts_the_browser_with_the_projects_engine_and_says_ok(string name)
    {
        var engine = Enum.Parse<BrowserEngine>(name);
        var folder = Project(engine);
        var machine = Machine();

        var (exit, text) = await DoctorAsync(machine);

        Assert.Equal((engine, folder), Assert.Single(machine.Launched));
        Assert.Contains(Ok, text, StringComparison.Ordinal);
        Assert.Equal(0, exit);
    }

    /// <summary>
    /// Why: files on the disk do not say the browser runs. When it does not, doctor has to say why,
    /// what to try, and fail. Only Selenium's time running out may be a first driver download.
    /// </summary>
    [Theory]
    [InlineData(nameof(BrowserEngine.Playwright), false)]
    [InlineData(nameof(BrowserEngine.Selenium), false)]
    [InlineData(nameof(BrowserEngine.Node), false)]
    [InlineData(nameof(BrowserEngine.Playwright), true)]
    [InlineData(nameof(BrowserEngine.Node), true)]
    public async Task A_browser_that_does_not_start_is_a_failure(string name, bool timedOut)
    {
        var engine = Enum.Parse<BrowserEngine>(name);
        var error = timedOut ? BrowserStart.TimedOut(engine) : "spawn UNKNOWN";
        Project(engine);

        var (exit, text) = await DoctorAsync(Machine(error));

        Assert.Contains($"browser start    FAILED — {error}", text, StringComparison.Ordinal);
        Assert.Contains(Doctor.SandboxHint, text, StringComparison.Ordinal);
        Assert.Equal(1, exit);
    }

    [Fact]
    public async Task Selenium_running_out_of_time_is_only_a_warning()
    {
        Project(BrowserEngine.Selenium);

        var (exit, text) = await DoctorAsync(Machine(BrowserStart.TimedOut(BrowserEngine.Selenium)));

        Assert.Contains("browser start    WARNING — could not finish in time", text, StringComparison.Ordinal);
        Assert.DoesNotContain("FAILED", text, StringComparison.Ordinal);
        Assert.Equal(0, exit);
    }

    /// <summary>Why: with no browser files there is nothing to start, and doctor already says what is missing.</summary>
    [Theory]
    [InlineData(nameof(BrowserEngine.Playwright))]
    [InlineData(nameof(BrowserEngine.Node))]
    public async Task Starts_nothing_without_the_browser_files(string name)
    {
        Project(Enum.Parse<BrowserEngine>(name));
        Directory.Delete(Path.Combine(root, "store"), recursive: true);
        var machine = Machine();

        var (_, text) = await DoctorAsync(machine);

        Assert.Empty(machine.Launched);
        Assert.Contains("browser          MISSING", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(nameof(BrowserEngine.Playwright), "browser          not checked")]
    [InlineData(nameof(BrowserEngine.Selenium), "browser start    not checked")]
    [InlineData(nameof(BrowserEngine.Node), "browser          not checked")]
    public async Task Starts_nothing_without_a_build(string name, string said)
    {
        var folder = Project(Enum.Parse<BrowserEngine>(name));
        Directory.Delete(folder, recursive: true);
        var machine = Machine();

        var (_, text) = await DoctorAsync(machine);

        Assert.Empty(machine.Launched);
        Assert.Contains(said, text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Starts_nothing_without_a_project()
    {
        Directory.CreateDirectory(root);
        var machine = Machine();

        var (_, text) = await DoctorAsync(machine);

        Assert.Empty(machine.Launched);
        Assert.Contains("browser          not checked", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the command doctor starts itself with is not for people, so the help does not name it; and
    /// what it says about a browser it could not open is one line, the one doctor prints.
    /// </summary>
    [Fact]
    public async Task The_hidden_command_is_not_in_the_help_and_says_one_line_when_it_cannot_start()
    {
        Directory.CreateDirectory(root);
        using var console = new ConsoleCapture();

        Assert.Equal(0, await CommandLine.RunAsync(["--help"]));
        Assert.DoesNotContain(BrowserStart.Command, console.Out, StringComparison.Ordinal);

        Assert.Equal(1, await CommandLine.RunAsync([BrowserStart.Command, nameof(BrowserEngine.Playwright), root]));
        Assert.Contains("Cueline.Playwright", Assert.Single(console.Error.Trim().Split('\n')), StringComparison.Ordinal);
    }

    private FakeMachine Machine(string? error = null) => new(HostOs.Linux)
    {
        BrowserError = error,
        Starting = { "node", "ffmpeg", "ffprobe" },
        OnPath = { ["google-chrome"] = "/usr/bin/google-chrome" },
        Variables = { ["PLAYWRIGHT_BROWSERS_PATH"] = Path.Combine(root, "store") },
    };

    private async Task<(int Exit, string Text)> DoctorAsync(FakeMachine machine)
    {
        using var output = new StringWriter();
        var exit = await Doctor.RunAsync(root, new Terminal(TextReader.Null, output, interactive: false), machine, fix: false);

        return (exit, output.ToString());
    }

    /// <summary>A project with nothing to sort out; returns the folder its browser is started from.</summary>
    private string Project(BrowserEngine engine)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """
            { "languages": ["en"], "voices": { "en": { "engine": "openai", "voice": "alloy" } }, "test": { "command": "npx playwright test" } }
            """);

        foreach (var browser in new[] { "chromium-1260", "chromium_headless_shell-1260" })
        {
            var installed = Directory.CreateDirectory(Path.Combine(root, "store", browser)).FullName;
            File.WriteAllText(Path.Combine(installed, "INSTALLATION_COMPLETE"), string.Empty);
        }

        if (engine == BrowserEngine.Node)
        {
            File.WriteAllText(Path.Combine(root, "package.json"),
                """{ "name": "shop", "devDependencies": { "@playwright/test": "^1.65.0", "@cueline/e2e": "^1.0.0" } }""");
            Package(Path.Combine(root, "node_modules", "@playwright", "test"));
            Package(Path.Combine(root, "node_modules", "@cueline", "e2e"));

            return Package(Path.Combine(root, "node_modules", "playwright-core"));
        }

        var adapter = engine == BrowserEngine.Selenium ? "Cueline.Selenium" : "Cueline.Playwright";
        var build = Directory.CreateDirectory(Path.Combine(root, "bin", "Debug", "net10.0")).FullName;

        File.WriteAllText(Path.Combine(root, "Shop.csproj"), $"""<Project><ItemGroup><PackageReference Include="{adapter}" /></ItemGroup></Project>""");
        File.WriteAllText(Path.Combine(build, "Shop.deps.json"), "{}");
        File.WriteAllText(Path.Combine(build, adapter + ".dll"), string.Empty);

        if (engine == BrowserEngine.Playwright)
            Package(Path.Combine(build, ".playwright", "package"));

        return build;
    }

    private static string Package(string folder)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "package.json"), """{ "version": "1.65.0" }""");
        File.WriteAllText(Path.Combine(folder, "browsers.json"), """{ "browsers": [ { "name": "chromium", "revision": "1260" } ] }""");

        return folder;
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}
