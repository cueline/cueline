using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

public sealed class DoctorNodeTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Why: in a fresh Playwright Test project nothing is installed yet, and doctor must say what a
    /// TypeScript project needs — Node.js, npm's packages, @cueline/e2e by the command that adds it —
    /// and never send anybody to 'dotnet build', which a project with no .NET cannot run.
    /// </summary>
    [Fact]
    public async Task Names_node_and_the_npm_packages_and_never_dotnet_build()
    {
        Project();

        var output = new StringWriter();
        var exit = await Doctor.RunAsync(root, new Terminal(TextReader.Null, output, interactive: false), new FakeMachine(HostOs.Windows), fix: false);
        var text = output.ToString();

        Assert.Equal(1, exit);
        Assert.Contains("node             MISSING", text);
        Assert.Contains($"run: {Doctor.InstallNode}", text);
        Assert.Contains("test             npx playwright test", text);
        Assert.Contains("@playwright/test MISSING", text);
        Assert.Contains("@cueline/e2e     MISSING", text);
        Assert.Contains("run: npm install --save-dev @cueline/e2e", text);
        Assert.Contains("browser          not checked — no Playwright in node_modules yet (run npm install)", text);
        Assert.DoesNotContain("dotnet build", text);
        Assert.DoesNotContain("cueline install browsers", text);
    }

    /// <summary>
    /// Why: the browser a Playwright Test project needs is the one its installed Playwright was made
    /// for. Doctor reads it from node_modules, names 'npx playwright install chromium' as the fix, and
    /// with --fix — after a yes — runs that installer through the project's own Playwright.
    /// </summary>
    [Fact]
    public async Task Reads_the_browser_from_node_modules_and_fixes_it_with_playwrights_installer()
    {
        Project(e2e: true);
        Installed("@playwright/test", "1.65.0");
        Installed("@cueline/e2e", "1.0.0");

        var core = Package(Path.Combine(root, "node_modules", "playwright-core"), "1.65.0", "1260");
        var machine = new FakeMachine(HostOs.Windows) { Starting = { "node", "ffmpeg", "ffprobe", "piper" }, Variables = { ["PLAYWRIGHT_BROWSERS_PATH"] = Path.Combine(root, "store") } };
        var reported = new StringWriter();

        await Doctor.RunAsync(root, new Terminal(TextReader.Null, reported, interactive: false), machine, fix: false);

        var text = reported.ToString();

        Assert.Contains("@playwright/test 1.65.0", text);
        Assert.Contains("@cueline/e2e     1.0.0", text);
        Assert.Contains("browser          MISSING — Playwright 1.65.0 drives Chromium 1260", text);
        Assert.Contains("run: npx playwright install chromium", text);
        Assert.Empty(machine.Ran);

        await Doctor.RunAsync(root, new Terminal(new StringReader("y\nn\n"), new StringWriter(), interactive: true), machine, fix: true);

        Assert.Equal(("node", Path.Combine(core, "cli.js")), (machine.Ran[0].Program, machine.Ran[0].Arguments[0]));
        Assert.Equal(["install", "chromium"], machine.Ran[0].Arguments.Skip(1));
    }

    /// <summary>
    /// Why: once the browser is there, the line says which one and where, as it does for .NET.
    /// </summary>
    [Fact]
    public async Task Says_where_the_browser_is_once_it_is_there()
    {
        Project(e2e: true);
        Package(Path.Combine(root, "node_modules", "playwright-core"), "1.65.0", "1260");

        var store = Path.Combine(root, "store");

        foreach (var folder in new[] { "chromium-1260", "chromium_headless_shell-1260" })
        {
            Directory.CreateDirectory(Path.Combine(store, folder));
            File.WriteAllText(Path.Combine(store, folder, "INSTALLATION_COMPLETE"), string.Empty);
        }

        var output = new StringWriter();

        await Doctor.RunAsync(root, new Terminal(TextReader.Null, output, interactive: false), new FakeMachine(HostOs.Linux) { Variables = { ["PLAYWRIGHT_BROWSERS_PATH"] = store } }, fix: false);

        Assert.Contains($"browser          Chromium 1260 for Playwright 1.65.0  {Path.Combine(store, "chromium-1260")}", output.ToString());
        Assert.Contains("run: npm install", output.ToString());
        Assert.DoesNotContain("--save-dev", output.ToString());
    }

    /// <summary>
    /// Why: in a TypeScript project cueline comes from npm, installed into the project and not onto the
    /// PATH, so "cueline install ffmpeg" there is "command not found". Started by npx, doctor names every
    /// cueline command as "npx --no-install cueline ..."; started any other way, its hints are what they always were.
    /// </summary>
    [Fact]
    public async Task Started_by_npx_names_its_own_commands_with_npx()
    {
        Project();

        var npx = new StringWriter();
        var machine = new FakeMachine(HostOs.Windows) { Starting = { "node" }, Variables = { [Launcher.Variable] = Launcher.Npx } };

        await Doctor.RunAsync(root, new Terminal(TextReader.Null, npx, interactive: false), machine, fix: false);

        var text = npx.ToString();

        Assert.Contains("run: npx --no-install cueline install ffmpeg", text);
        Assert.Contains("'npx --no-install cueline doctor --fix'", text);
        Assert.DoesNotContain("npx npx", text);
        Assert.DoesNotContain("npx cueline.json", text);
        Assert.Contains("run: npm install --save-dev @cueline/e2e", text);

        var plain = new StringWriter();

        await Doctor.RunAsync(root, new Terminal(TextReader.Null, plain, interactive: false), new FakeMachine(HostOs.Windows) { Starting = { "node" } }, fix: false);

        Assert.Contains("run: cueline install ffmpeg", plain.ToString());
        Assert.DoesNotContain("npx --no-install", plain.ToString());
    }

    /// <summary>A Playwright Test project with Cueline added and nothing installed.</summary>
    private void Project(bool e2e = false)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "package.json"), $$"""
            { "name": "shop", "devDependencies": { "@playwright/test": "^1.65.0"{{(e2e ? ", \"@cueline/e2e\": \"^1.0.0\"" : string.Empty)}} } }
            """);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """
            { "languages": ["en"], "voices": { "en": { "engine": "piper", "voice": "en.onnx" } }, "test": { "command": "npx playwright test" } }
            """);
    }

    /// <summary>What npm leaves of Playwright: playwright-core, its version and its browser list.</summary>
    private static string Package(string folder, string version, string revision)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "cli.js"), string.Empty);
        File.WriteAllText(Path.Combine(folder, "package.json"), $$"""{ "name": "playwright-core", "version": "{{version}}" }""");
        File.WriteAllText(Path.Combine(folder, "browsers.json"), $$"""
            { "browsers": [ { "name": "chromium", "revision": "{{revision}}", "browserVersion": "159.0.8154.6" } ] }
            """);

        return folder;
    }

    private void Installed(string package, string version)
    {
        var folder = Path.Combine([root, "node_modules", .. package.Split('/')]);

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "package.json"), $$"""{ "name": "{{package}}", "version": "{{version}}" }""");
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}
