namespace Cueline.Cli.Installers;

/// <summary>
/// The browser Playwright drives.
/// <para>
/// Playwright does not use the Chrome or Edge already on the machine. Each Playwright version is made
/// for one particular Chromium build and downloads that build once, into a shared folder, where every
/// project on the same version finds it. After upgrading Playwright the download has to happen again.
/// </para>
/// <para>
/// The <c>playwright.ps1</c> a build leaves in <c>bin/</c> is Playwright's own script for this, from
/// Microsoft, and needs PowerShell 7. This does the same thing without PowerShell: it runs the
/// driver's own Node.js on the driver's own command line, which is all the script does in the end.
/// </para>
/// </summary>
internal static class Browsers
{
    /// <summary>
    /// The driver the project's build left behind, so the browser matches the Playwright the project
    /// actually uses. Only build outputs are looked at — <c>bin/&lt;configuration&gt;/&lt;framework&gt;/</c> —
    /// never films, caches or anything else under the project. With several builds (Debug and
    /// Release, two frameworks) the one built last, by its <c>.deps.json</c>.
    /// </summary>
    public static PlaywrightDriver? FindInProject(IMachine machine, string root)
    {
        ArgumentNullException.ThrowIfNull(machine);

        return Builds(root)
            .Select(PlaywrightDriver.Read)
            .FirstOrDefault(d => d is not null);
    }

    /// <summary>The project's build outputs, the one built last first.</summary>
    public static IEnumerable<string> Builds(string root)
    {
        var bin = Path.Combine(root, "bin");

        if (!Directory.Exists(bin))
            return [];

        return Directory.EnumerateDirectories(bin)
            .SelectMany(Directory.EnumerateDirectories)
            .Select(f => (Folder: f, Built: BuiltAt(f)))
            .Where(b => b.Built is not null)
            .OrderByDescending(b => b.Built)
            .Select(b => b.Folder);
    }

    /// <summary>When the build in <paramref name="folder"/> was made, or <c>null</c> when it holds none.</summary>
    private static DateTime? BuiltAt(string folder)
    {
        var deps = Directory.EnumerateFiles(folder, "*.deps.json").Select(File.GetLastWriteTimeUtc).ToList();

        return deps.Count == 0 ? null : deps.Max();
    }

    /// <summary>
    /// Whether the project films a desktop application, and so needs no browser at all: its project
    /// file references a <c>Cueline.Desktop</c> package or project.
    /// </summary>
    public static bool IsDesktop(string root)
        => Directory.Exists(root) && Directory.EnumerateFiles(root, "*.csproj")
            .Any(p => File.ReadAllText(p).Contains("Cueline.Desktop", StringComparison.Ordinal));

    /// <summary>
    /// Whether the project's stories are on Selenium WebDriver, and so need no browser from Playwright:
    /// its project file references a <c>Cueline.Selenium</c> package or project (the xUnit adapter
    /// included), and none that drives Playwright. A project with both still needs Playwright's browser.
    /// </summary>
    public static bool IsSelenium(string root)
    {
        if (!Directory.Exists(root))
            return false;

        var projects = Directory.EnumerateFiles(root, "*.csproj").Select(File.ReadAllText).ToList();

        return projects.Any(p => p.Contains("Cueline.Selenium", StringComparison.Ordinal))
            && !projects.Any(p => OnPlaywright.Any(package => p.Contains(package, StringComparison.Ordinal)));
    }

    /// <summary>What a project on Playwright references: the package itself, or an adapter that brings it.</summary>
    /// <summary>The environment variables naming the folders Chrome installs into on Windows.</summary>
    private static readonly string[] ProgramFolders = ["ProgramFiles", "ProgramFiles(x86)", "LOCALAPPDATA"];

    /// <summary>The names Chrome and Chromium go by on Linux, in the order they are looked for.</summary>
    private static readonly string[] LinuxChromes = ["google-chrome", "google-chrome-stable", "chromium", "chromium-browser"];

    private static readonly string[] OnPlaywright = ["Cueline.Playwright", "Cueline.Playwright.XUnit", "Cueline.Playwright.NUnit", "Cueline.Playwright.MSTest"];

    /// <summary>
    /// What a Selenium project is told instead of a download: Selenium starts a browser already on the
    /// machine and Selenium Manager fetches the driver for it by itself, so there is nothing to install.
    /// </summary>
    public const string SeleniumNeedsNothing =
        "Selenium needs no browser install from Cueline: it starts the Chrome on this machine, and Selenium Manager fetches the matching driver on the first run.";

    /// <summary>
    /// Where Chrome is on this machine, or <c>null</c> when it is in none of the places it installs
    /// itself to. Only folders and the PATH are looked at — no program is started and nothing is
    /// downloaded — so a Chrome somewhere else is simply not found, which is a note, never a failure.
    /// </summary>
    public static string? FindChrome(IMachine machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        switch (machine.Os)
        {
            case HostOs.Windows:
                {
                    var folders = ProgramFolders
                        .Select(machine.Environment)
                        .OfType<string>()
                        .Where(f => f.Length > 0)
                        .Select(f => Path.Combine(f, "Google", "Chrome", "Application"));

                    return folders.FirstOrDefault(machine.FolderExists);
                }

            case HostOs.MacOS:
                return machine.FolderExists("/Applications/Google Chrome.app") ? "/Applications/Google Chrome.app" : null;

            default:
                return LinuxChromes
                    .Select(machine.Which)
                    .FirstOrDefault(p => p is not null);
        }
    }

    /// <summary>The driver that came with the <c>cueline</c> tool itself.</summary>
    public static PlaywrightDriver? Tool() => PlaywrightDriver.Read(AppContext.BaseDirectory);

    /// <summary>
    /// Where Playwright keeps its browsers: <c>PLAYWRIGHT_BROWSERS_PATH</c> when it is set, otherwise
    /// the per-user cache Playwright itself uses on each system.
    /// </summary>
    public static string Store(IMachine machine, PlaywrightDriver driver)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(driver);

        var set = machine.Environment("PLAYWRIGHT_BROWSERS_PATH");

        if (set == "0")
            return Path.Combine(driver.Package, ".local-browsers");

        if (!string.IsNullOrWhiteSpace(set))
            return set;

        var home = machine.Environment("HOME") ?? machine.Environment("USERPROFILE") ?? string.Empty;

        return machine.Os switch
        {
            HostOs.Windows => Path.Combine(machine.Environment("LOCALAPPDATA") ?? Path.Combine(home, "AppData", "Local"), "ms-playwright"),
            HostOs.MacOS => Path.Combine(home, "Library", "Caches", "ms-playwright"),
            _ => Path.Combine(machine.Environment("XDG_CACHE_HOME") ?? Path.Combine(home, ".cache"), "ms-playwright"),
        };
    }

    /// <summary>
    /// Whether the Chromium build this driver wants is there: the browser itself and the smaller
    /// headless shell Playwright uses when nothing is shown, both of which the install puts down.
    /// </summary>
    public static bool Installed(IMachine machine, PlaywrightDriver driver)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(driver);

        var store = Store(machine, driver);

        // Playwright writes INSTALLATION_COMPLETE last. A folder without it is a download that was
        // interrupted, and a browser that will not start.
        return Complete(Path.Combine(store, $"chromium-{driver.Revision}"))
            && Complete(Path.Combine(store, $"chromium_headless_shell-{driver.Revision}"));

        bool Complete(string folder)
            => machine.FolderExists(folder) && File.Exists(Path.Combine(folder, "INSTALLATION_COMPLETE"));
    }

    /// <summary>The command that downloads the Chromium build this driver wants.</summary>
    public static InstallPlan Plan(IMachine machine, PlaywrightDriver driver)
    {
        ArgumentNullException.ThrowIfNull(driver);

        return new InstallPlan(
            driver.Node(machine),
            [Path.Combine(driver.Package, "cli.js"), "install", "chromium"],
            Store(machine, driver));
    }

    /// <summary>
    /// Downloads the browser for the project found at <paramref name="root"/>, saying what that means
    /// and where it goes. Without a build of the project, the tool's own Playwright is used, and the
    /// output says so.
    /// </summary>
    public static async Task<int> InstallAsync(IMachine machine, string root, TextWriter output, bool dryRun = false)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(output);

        if (IsDesktop(root))
        {
            output.WriteLine($"{root} films a desktop application, through UI Automation: it drives no browser,");
            output.WriteLine("so there is nothing to install. (ffmpeg it does need: cueline install ffmpeg.)");

            return 0;
        }

        if (IsSelenium(root))
        {
            output.WriteLine(SeleniumNeedsNothing);

            return 0;
        }

        // A Playwright Test project has its Playwright in node_modules, not in a .NET build.
        if (NodeProject.FindIn(root) is { UsesPlaywrightTest: true } node)
            return await InstallForNodeAsync(machine, node, output, dryRun);

        var driver = FindInProject(machine, root);

        if (driver is null)
        {
            // The tool's own driver carries the Node.js of the machine it was built on and no other,
            // so it is a fallback only where that Node.js is there.
            driver = Tool() is { } tool && File.Exists(tool.Node(machine)) ? tool : throw new CuelineException(
                $"There is no build of the project under {root} to read its Playwright version from. " +
                "Run 'dotnet build' first, then this again.");

            output.WriteLine($"No build of the project under {root} — using the Playwright that came with cueline ({driver.Version}).");
            output.WriteLine("If the project uses a different Playwright version, run 'dotnet build' and then this again.");
            output.WriteLine();
        }

        return await RunPlanAsync(machine, driver, Plan(machine, driver), output, dryRun);
    }

    /// <summary>
    /// The browser for a Playwright Test project: the Chromium build its own Playwright, in
    /// <c>node_modules</c>, was made for — downloaded by that Playwright's installer, which is what
    /// <c>npx playwright install chromium</c> runs. Never <c>dotnet build</c>: the project has no .NET.
    /// </summary>
    private static async Task<int> InstallForNodeAsync(IMachine machine, NodeProject node, TextWriter output, bool dryRun)
    {
        var driver = node.Playwright() ?? throw new CuelineException(
            $"There is no Playwright in {Path.Combine(node.Folder, "node_modules")} yet to read its version from. " +
            $"Run 'npm install' first, then this again (or '{NodeProject.InstallBrowser}', which is the same download).");

        var cli = Path.Combine(driver.Package, "cli.js");

        if (!File.Exists(cli))
            throw new CuelineException(
                $"Playwright's installer is not where npm should have put it ({cli}). Run 'npm install' again, " +
                $"or '{NodeProject.InstallBrowser}' yourself.");

        output.WriteLine($"The project's tests run on Playwright Test; this is what '{NodeProject.InstallBrowser}' does.");

        // The installer npx would start, by its path: no PATH lookup of npx.cmd, and it works from
        // whichever folder this was run in. Node.js is the project's own, on the PATH.
        return await RunPlanAsync(machine, driver, new InstallPlan("node", [cli, "install", "chromium"], Store(machine, driver)), output, dryRun);
    }

    private static async Task<int> RunPlanAsync(IMachine machine, PlaywrightDriver driver, InstallPlan plan, TextWriter output, bool dryRun)
    {
        var build = driver.BrowserVersion is null ? $"Chromium build {driver.Revision}" : $"Chromium {driver.BrowserVersion} (build {driver.Revision})";

        output.WriteLine("Playwright drives a real browser, but not the Chrome or Edge you browse with: each");
        output.WriteLine("Playwright version is made for one Chromium build and downloads that build once.");
        output.WriteLine($"This downloads the {build} that matches Playwright {driver.Version}");
        output.WriteLine($"into {plan.Lands}");
        output.WriteLine("— a shared folder: every project on the same Playwright version uses the same copy.");
        output.WriteLine();
        output.WriteLine($"Playwright of the project: {driver.Folder}");

        if (Installed(machine, driver))
        {
            output.WriteLine($"Already there: {Path.Combine(plan.Lands, $"chromium-{driver.Revision}")}");
            output.WriteLine("Nothing to do.");

            return 0;
        }

        // The Node.js inside a .NET build's driver, or an npm project's own, on the PATH.
        var shipped = Path.IsPathRooted(plan.Program);

        if (shipped && !File.Exists(plan.Program))
            throw new CuelineException(
                $"Playwright's Node.js is not where its build should have put it ({plan.Program}). " +
                "Run 'dotnet build' again, then this again.");

        if (!shipped && !dryRun && !await machine.StartsAsync(plan.Program!))
            throw new CuelineException($"Node.js is not on the PATH, and Playwright's installer runs on it: {Commands.Doctor.InstallNode}.");

        output.WriteLine(shipped
            ? "Running Playwright's own installer, with the Node.js that ships inside it:"
            : "Running Playwright's own installer, with the project's Node.js:");
        output.WriteLine($"  {plan.CommandLine}");

        if (machine.Os == HostOs.Linux)
            output.WriteLine($"On Linux, Chromium also needs system libraries. If it will not start, run: sudo {plan.Program} {plan.Arguments[0]} install-deps chromium");

        if (dryRun)
        {
            output.WriteLine();
            output.WriteLine("--dry-run: nothing was run.");

            return 0;
        }

        output.WriteLine();

        var exit = await machine.RunAsync(plan.Program!, plan.Arguments);

        output.WriteLine();
        output.WriteLine(exit == 0
            ? $"Done: {Path.Combine(plan.Lands, $"chromium-{driver.Revision}")}"
            : $"Playwright's installer stopped with exit code {exit}. Run the command above yourself to see why.");

        return exit;
    }
}
