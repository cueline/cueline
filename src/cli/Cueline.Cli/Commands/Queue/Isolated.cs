using Cueline.Artifacts;
using Cueline.Cli.Sandbox;
using Cueline.Render;

namespace Cueline.Cli.Commands;

/// <summary>
/// The recording half of <c>cueline render --isolated</c>: the story measured and filmed inside
/// Windows Sandbox, while the narration before it and the cut after it happen here, as always.
/// <para>
/// Why a Sandbox: a desktop recording films the real screen. Everything the person has open — mail,
/// Teams, a notification — is one window away from the frame, and their mouse belongs to the story
/// until it ends. Inside the Sandbox there is nothing of theirs to film, and the Sandbox's own mouse is
/// the one that moves.
/// </para>
/// <para>
/// The recording lands where it always does — the story's working folder in the cache, which the
/// Sandbox may write to — so the cut that follows cannot tell an isolated recording from any other.
/// </para>
/// </summary>
internal static partial class Isolated
{
    /// <summary>The kinds of installer the bootstrap knows how to run without asking anything.</summary>
    internal static readonly string[] InstallerKinds = [".exe", ".msi", ".ps1", ".reg"];

    /// <summary>
    /// Refuses at once when this machine cannot record this project in Windows Sandbox — no Windows,
    /// no Sandbox, a tool that cannot be lent, an installer that is not there — before the narration,
    /// which may cost money, is made for a recording that cannot happen.
    /// </summary>
    public static void EnsurePossible(Workspace workspace, IMachine machine)
    {
        if (machine.Os != HostOs.Windows)
            throw new RenderException("--isolated records inside Windows Sandbox, which only Windows has. Run it without --isolated here.");

        Launcher(machine);
        Tools(machine, Path.GetDirectoryName(workspace.AssemblyPath)!, IsDesktop(workspace));
        Installers(workspace);
        SharedFolders(workspace);
        MachineVariables(workspace.Config.Sandbox.Env);
        BetweenStories(workspace);
    }

    /// <summary>Plans the run, starts the Sandbox, waits for it, and requires what each play leaves behind.</summary>
    public static async Task RecordAsync(Workspace workspace, FoundStory story, Language? language, bool measure, IMachine machine, TextWriter output)
    {
        EnsurePossible(workspace, machine);

        var launcher = Launcher(machine);

        // Before anything is cleared or prepared: a Sandbox still open may be writing into the very
        // folders this run would empty.
        await SandboxSession.RefuseIfOpenAsync(launcher);

        var plays = Plays(workspace, story, language, measure);
        var warnings = new List<string>();
        var request = Request(workspace, story.Story, plays, machine, viaLogon: launcher is ClassicLauncher, warnings);

        foreach (var warning in warnings)
            output.WriteLine($"sandbox    WARNING — {warning}");

        if (Localhost(workspace.Config.Url))
            output.WriteLine(
                $"sandbox    WARNING — \"url\" is {workspace.Config.Url}: inside the Sandbox, localhost is the Sandbox itself. " +
                "Start the application there (\"sandbox.installers\") or use an address the Sandbox can reach");

        foreach (var play in plays)
            TestRunner.ClearEvidence(play.Evidence);

        // Shared with the Sandbox, so it has to exist: Windows Sandbox does not start with a missing host folder.
        Directory.CreateDirectory(workspace.ArtifactsFor(story.Story.Slug));

        var (configuration, staging, wsb, session) = Stage(workspace, request, launcher, output);

        // Ctrl+C ends this process without running any finally: close the Sandbox on the way out, or
        // it stays open and the next run is refused.
        ConsoleCancelEventHandler stop = (_, _) => launcher.StopAsync().Wait(WsbLauncher.CommandTimeout);
        Console.CancelKeyPress += stop;

        try
        {
            var result = await session.RunAsync(configuration, wsb, staging);

            Require(result, plays, story.Type.FullName!, staging);
        }
        finally
        {
            Console.CancelKeyPress -= stop;
        }
    }

    /// <summary>
    /// Everything a Sandbox is started from: its configuration, the staging folder with the request and
    /// scripts written into it, the <c>.wsb</c> file, and the session that runs it.
    /// </summary>
    private static (WsbConfiguration Configuration, string Staging, string Wsb, SandboxSession Session) Stage(
        Workspace workspace, SandboxRequest request, ISandboxLauncher launcher, TextWriter output)
    {
        var configuration = SandboxPlan.Configuration(request);
        var staging = SandboxStaging.For(workspace.Paths.Cache);
        var wsb = SandboxStaging.Prepare(staging, request, configuration);

        return (configuration, staging, wsb, new SandboxSession(launcher, SandboxTimeouts.For(workspace.Config.Sandbox.TimeoutMinutes), output));
    }

    /// <summary>Whether a story's own <c>"sandbox"</c> settings — its line's, its [CuelineSetting]s — differ from the project's.</summary>
    private static bool DiffersInSandbox(Workspace workspace, Story story)
    {
        if (story.Line is null && story.Settings.Count == 0)
            return false;

        var own = workspace.ConfigFor(new ConfigScope(story.Line, story.Settings.Count > 0 ? story.Settings : null)).Sandbox;

        return !string.Equals(
            System.Text.Json.JsonSerializer.Serialize(own),
            System.Text.Json.JsonSerializer.Serialize(workspace.Config.Sandbox),
            StringComparison.Ordinal);
    }

    /// <summary>
    /// Refuses to go on unless the Sandbox said every play went through and each left its file —
    /// the same proof a play here has to give.
    /// </summary>
    internal static void Require(SandboxResult result, IReadOnlyList<SandboxPlay> plays, string storyType, string staging)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.ExitCode != 0)
        {
            var why = result.Plays is [.., var last] && last.ExitCode == TestRunner.ZeroTestsRan
                ? $" No test of '{storyType}' was found to run."
                : string.Empty;

            throw new RenderException(
                $"The story did not play in Windows Sandbox: {result.Message ?? $"exit code {result.ExitCode}."}{why} " +
                $"What it printed is in {Path.Combine(staging, SandboxStaging.Log)}. " +
                "Nothing was cut, because a film of a run that failed would show the failure.");
        }

        foreach (var play in plays)
            TestRunner.RequireEvidence(play.Evidence, storyType);
    }

    /// <summary>
    /// The <c>wsb</c> command line when Windows has it — it runs commands in the Sandbox and closes it
    /// again — otherwise <c>WindowsSandbox.exe</c> with a logon command.
    /// </summary>
    internal static ISandboxLauncher Launcher(IMachine machine)
    {
        var processes = new RealSandboxProcesses();

        if (machine.Which("wsb") is { } wsb)
            return new WsbLauncher(processes, wsb);

        if (WindowsSandboxProbe.Classic(machine) is { } classic)
            return new ClassicLauncher(processes, classic);

        throw new RenderException(
            "Windows Sandbox is not on this machine, or not switched on. 'cueline doctor' says what it needs " +
            "(Windows Pro, Enterprise or Education, virtualization, the Windows Sandbox feature).");
    }
}
