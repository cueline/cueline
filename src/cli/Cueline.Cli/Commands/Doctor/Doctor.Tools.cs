using Cueline.Artifacts;
using Cueline.Cli.Installers;

namespace Cueline.Cli.Commands;

internal static partial class Doctor
{
    /// <summary>
    /// The fix for a missing ffmpeg or ffprobe — once for the pair, since one install brings both.
    /// When winget has already put it on the disk and only this terminal's PATH is old, installing it
    /// again is the wrong advice.
    /// </summary>
    private static DoctorFix? FfmpegFix(string program, IMachine machine, TextWriter output, List<DoctorFix> fixes)
    {
        var landed = Ffmpeg.Locate(machine, program);

        if (landed is not null)
        {
            output.WriteLine($"{FixIndent}installed at {landed}, but not on this terminal's PATH");

            return fixes.Any(f => f.Command == OpenANewTerminal) ? null : Fix(output, OpenANewTerminal);
        }

        if (fixes.Any(f => f.Command == InstallFfmpeg))
        {
            output.WriteLine($"{FixIndent}run: {InstallFfmpeg}");

            return null;
        }

        return Fix(output, InstallFfmpeg, () => Ffmpeg.InstallAsync(machine, output));
    }

    /// <summary>
    /// The browser line of a project on Selenium WebDriver: information, never a fix. There is no
    /// Playwright Chromium to look for, and the driver is Selenium Manager's to fetch on the first run;
    /// what can be said without starting anything or going online is whether Chrome is where it installs.
    /// </summary>
    internal static string SeleniumBrowser(IMachine machine)
        => Browsers.FindChrome(machine) is { } chrome
            ? $"browser          Selenium: Chrome  {chrome}; Selenium Manager fetches its driver on the first run"
            : "browser          Selenium: Chrome not found where it installs; Selenium Manager fetches the driver on the first run, " +
              "and a story needs a Chrome (or SeleniumOptions.Driver for another browser)";

    /// <summary>
    /// Whether the project's browser is there. Looked for only in a project that has been built: the
    /// browser a project needs is the one its own Playwright version was made for, and that version is
    /// known only from the build.
    /// </summary>
    private static DoctorFix? Browser(string? project, IMachine machine, TextWriter output)
    {
        if (project is null)
        {
            output.WriteLine("browser          not checked — no cueline.json here, so no project to check it for");

            return null;
        }

        var driver = Browsers.FindInProject(machine, project);

        if (driver is null)
        {
            output.WriteLine("browser          not checked — no Playwright in the project's build yet (run dotnet build); a desktop project needs none");

            return null;
        }

        var store = Browsers.Store(machine, driver);

        if (Browsers.Installed(machine, driver))
        {
            output.WriteLine($"browser          Chromium {driver.Revision} for Playwright {driver.Version}  {Path.Combine(store, $"chromium-{driver.Revision}")}");

            return null;
        }

        output.WriteLine($"browser          MISSING — Playwright {driver.Version} drives Chromium {driver.Revision}, which is not in {store}");

        return Fix(output, InstallBrowsers, () => Browsers.InstallAsync(machine, project, output));
    }

    /// <summary>
    /// What a Playwright Test project needs that a .NET one does not: Node.js, the command that plays
    /// its stories, <c>@playwright/test</c> and <c>@cueline/e2e</c> installed, and the Chromium build
    /// the installed Playwright drives — whose fix is <c>npx playwright install chromium</c>, run with
    /// --fix through the project's own Playwright, never <c>dotnet build</c>.
    /// </summary>
    private static async Task<IReadOnlyList<DoctorFix>> NodeAsync(NodeProject node, ProjectConfig project, IMachine machine, TextWriter output)
    {
        var fixes = new List<DoctorFix>();
        var hasNode = await FoundAsync("node", "runs the tests: Playwright Test is a Node.js program", machine, output);

        if (!hasNode)
            fixes.Add(Fix(output, InstallNode));

        if (string.IsNullOrWhiteSpace(project.Test.Command))
        {
            output.WriteLine("test             MISSING — cueline.json has no \"test\": { \"command\": ... }, so cueline render cannot play the stories");
            fixes.Add(Fix(output, $"add \"test\": {{ \"command\": \"{NodeProject.TestCommand}\" }} to cueline.json"));
        }
        else
        {
            output.WriteLine($"test             {project.Test.Command}");
        }

        var install = node.DeclaresE2e ? "npm install" : $"npm install --save-dev {NodeProject.E2ePackage}";

        foreach (var (package, what, fix) in new[]
        {
            (NodeProject.PlaywrightTest, "runs the tests", "npm install"),
            (NodeProject.E2ePackage, "the stories' steps, camera and recording", install),
        })
        {
            if (node.Installed(package) is { } version)
            {
                output.WriteLine($"{package,-16} {version}  {Path.Combine(node.Folder, "node_modules", package.Replace('/', Path.DirectorySeparatorChar))}");
                continue;
            }

            output.WriteLine($"{package,-16} MISSING — {what}; not in {Path.Combine(node.Folder, "node_modules")}");

            if (fixes.Any(f => f.Command == fix))
                output.WriteLine($"{FixIndent}run: {fix}");
            else
                fixes.Add(Fix(output, fix));
        }

        var driver = node.Playwright();

        if (driver is null)
        {
            output.WriteLine("browser          not checked — no Playwright in node_modules yet (run npm install)");

            return fixes;
        }

        var store = Browsers.Store(machine, driver);

        if (Browsers.Installed(machine, driver))
        {
            output.WriteLine($"browser          Chromium {driver.Revision} for Playwright {driver.Version}  {Path.Combine(store, $"chromium-{driver.Revision}")}");

            if (hasNode)
                await StartAsync(BrowserEngine.Node, driver.Package, machine, output, fixes);

            return fixes;
        }

        output.WriteLine($"browser          MISSING — Playwright {driver.Version} drives Chromium {driver.Revision}, which is not in {store}");

        // The same installer npx would start, by its path: no PATH lookup of npx.cmd, and it works from
        // whichever folder doctor was run in.
        var cli = Path.Combine(driver.Package, "cli.js");

        fixes.Add(Fix(
            output,
            NodeProject.InstallBrowser,
            hasNode && File.Exists(cli) ? () => machine.RunAsync("node", [cli, "install", "chromium"]) : null));

        return fixes;
    }

    /// <summary>The fix for a missing Node.js, as doctor names it.</summary>
    public const string InstallNode = "install Node.js 20 or later (https://nodejs.org), so 'node' and 'npx' are on the PATH";
}
