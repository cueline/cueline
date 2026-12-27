using System.Text;
using System.Text.Json.Nodes;
using System.Xml.Linq;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Cli.Sandbox;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// Recording in Windows Sandbox (<c>cueline render --isolated</c>), without a Sandbox: the <c>.wsb</c>
/// configuration, the folder rules, the bootstrap script, the files that carry the outcome back, and
/// the waiting — with fake processes and a fake clock. A test that really started a Sandbox would take
/// over the screen of whoever ran it.
/// </summary>
public sealed class SandboxTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public SandboxTests() => Directory.CreateDirectory(root);

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Why: the whole point of isolation is that nothing of the person's work reaches the frame and
    /// nothing in the Sandbox changes what they built. The test project's build must be shared
    /// read-only; only the story's own working folder (where the recording lands) and the staging
    /// folder with write access — never the rest of the cache, with other stories and every spoken
    /// clip — and the films folder not at all; .NET, ffmpeg and the browser are lent read-only.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_build_is_shared_read_only_only_the_storys_work_writable_and_the_films_not_at_all()
    {
        var request = Request(tools: new SandboxTools(Folder("dotnet"), Folder("ffmpeg"), Folder("ms-playwright")));
        var folders = SandboxPlan.Folders(request);

        var tests = Assert.Single(folders, f => f.SandboxFolder == SandboxFolders.TestsIn);
        Assert.True(tests.ReadOnly);
        Assert.Equal(Path.GetDirectoryName(request.AssemblyPath), tests.HostFolder);

        var work = Assert.Single(folders, f => f.SandboxFolder == @"C:\Cueline\cache\work\checkout");
        Assert.False(work.ReadOnly);
        Assert.Equal(request.Paths.WorkFor("checkout"), work.HostFolder);

        var staging = Assert.Single(folders, f => f.SandboxFolder == SandboxFolders.Staging);
        Assert.False(staging.ReadOnly);
        Assert.Equal(SandboxStaging.For(request.Paths.Cache), staging.HostFolder);

        // Those two are the only writable folders, and the cache itself is not shared.
        Assert.Equal(2, folders.Count(f => !f.ReadOnly));
        Assert.DoesNotContain(folders, f => f.HostFolder == request.Paths.Cache);
        Assert.DoesNotContain(folders, f => f.HostFolder == request.Paths.Films);

        Assert.All(
            new[] { SandboxFolders.Dotnet, SandboxFolders.Ffmpeg, SandboxFolders.Browsers },
            inside => Assert.True(Assert.Single(folders, f => f.SandboxFolder == inside).ReadOnly));
    }

    /// <summary>
    /// Why: Windows Sandbox refuses to start when a mapped host folder does not exist, so a project
    /// without assets or scripts must not map them; a tool that is not lent must not be mapped either.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Only_folders_that_exist_are_mapped()
    {
        var bare = SandboxPlan.Folders(Request());

        Assert.Equal(3, bare.Count);

        Directory.CreateDirectory(Path.Combine(root, "project", ".cueline", "assets"));
        Directory.CreateDirectory(Path.Combine(root, "project", ".cueline", "scripts"));

        var full = SandboxPlan.Folders(Request());

        Assert.Contains(full, f => f.SandboxFolder == SandboxFolders.AssetsIn && f.ReadOnly);
        Assert.Contains(full, f => f.SandboxFolder == SandboxFolders.ScriptsIn && f.ReadOnly);
    }

    /// <summary>
    /// Why: the clipboard and the microphone are on by default in Windows Sandbox. Both are ways for
    /// the person's own work into the Sandbox — a password pasted a minute ago — so every element that
    /// could carry it is written as Disable, never left to the default. The rest follows "sandbox" in
    /// cueline.json.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_wsb_file_switches_off_everything_that_could_carry_the_persons_work_in()
    {
        var request = Request(settings: new SandboxEntry { MemoryInMB = 8192, Networking = false, VGpu = false });
        var xml = XElement.Parse(SandboxPlan.Configuration(request).ToXml());

        Assert.Equal("Configuration", xml.Name.LocalName);

        foreach (var element in new[] { "ClipboardRedirection", "AudioInput", "VideoInput", "PrinterRedirection" })
            Assert.Equal("Disable", xml.Element(element)?.Value);

        Assert.Equal("Disable", xml.Element("Networking")?.Value);
        Assert.Equal("Disable", xml.Element("vGPU")?.Value);
        Assert.Equal("8192", xml.Element("MemoryInMB")?.Value);

        var mapped = xml.Element("MappedFolders")!.Elements("MappedFolder").ToList();

        Assert.Contains(mapped, m => m.Element("SandboxFolder")?.Value == SandboxFolders.TestsIn && m.Element("ReadOnly")?.Value == "true");
        Assert.Contains(mapped, m => m.Element("SandboxFolder")?.Value == SandboxFolders.Staging && m.Element("ReadOnly")?.Value == "false");

        var defaults = XElement.Parse(SandboxPlan.Configuration(Request()).ToXml());

        Assert.Equal("Enable", defaults.Element("Networking")?.Value);
        Assert.Equal("Enable", defaults.Element("vGPU")?.Value);
        Assert.Equal("4096", defaults.Element("MemoryInMB")?.Value);
    }

    /// <summary>
    /// Why: with the wsb command line the bootstrap is started by wsb exec, so a logon command would
    /// run it a second time; without wsb the logon command is the only way in, and it has to close the
    /// Sandbox when done, since nothing on the host can. The one-line form is what wsb start --config
    /// takes as a single argument.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_logon_command_is_there_only_without_wsb_and_closes_the_sandbox()
    {
        var withWsb = XElement.Parse(SandboxPlan.Configuration(Request(viaLogon: false)).ToXml());
        var withoutWsb = SandboxPlan.Configuration(Request(viaLogon: true));
        var logon = XElement.Parse(withoutWsb.ToXml()).Element("LogonCommand")?.Element("Command")?.Value;

        Assert.Null(withWsb.Element("LogonCommand"));
        Assert.NotNull(logon);
        Assert.Contains(@"C:\Cueline\cache\sandbox\bootstrap.ps1", logon, StringComparison.Ordinal);
        Assert.EndsWith("-CloseWhenDone", logon, StringComparison.Ordinal);
        Assert.DoesNotContain('\n', withoutWsb.ToXml(indented: false));
    }

    /// <summary>
    /// Why: the story inside the Sandbox reads cueline.json like any other run, and must find the same
    /// settings — the picture size above all — but with its folders where they are inside the Sandbox.
    /// Spoken clips kept somewhere shared (cacheDirectory) are not shared with the Sandbox, so that key
    /// goes; and the file is read without regard to case, so "Paths" is replaced too.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_sandbox_reads_the_same_settings_with_its_own_folders()
    {
        var written = SandboxPlan.Config("""
            {
              // a comment, and a trailing comma
              "capture": { "width": 1280, "height": 720 },
              "Paths": { "films": "films", "cache": "D:/shared/cache" },
              "cacheDirectory": "D:/shared/speech",
              "desktop": { "frameGuard": "warn" },
            }
            """);

        var json = JsonNode.Parse(written)!.AsObject();

        Assert.Equal(1280, json["capture"]!["width"]!.GetValue<int>());
        Assert.Equal("warn", json["desktop"]!["frameGuard"]!.GetValue<string>());
        Assert.False(json.ContainsKey("cacheDirectory"));
        Assert.False(json.ContainsKey("Paths"));
        Assert.Equal(SandboxFolders.Cache, json["paths"]!["cache"]!.GetValue<string>());
        Assert.Equal(SandboxFolders.Films, json["paths"]!["films"]!.GetValue<string>());
        Assert.Equal(SandboxFolders.AssetsIn, json["paths"]!["assets"]!.GetValue<string>());

        // A project without cueline.json still gets one inside, to be found by walking up.
        Assert.Equal(SandboxFolders.Cache, JsonNode.Parse(SandboxPlan.Config(null))!["paths"]!["cache"]!.GetValue<string>());
    }

    /// <summary>
    /// Why: inside the Sandbox the story is played from the copy of the build, exactly as it would be
    /// played here — the same arguments, the assembly swapped for the copy, and the process started in
    /// the same place relative to the project. A command starting anywhere else has no place inside.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_test_command_is_rewritten_for_the_copy_inside_the_sandbox()
    {
        var project = Path.Combine(root, "project");
        var assembly = Path.Combine(project, "bin", "Debug", "net10.0", "Stories.dll");
        var output = Path.GetDirectoryName(assembly)!;

        var application = SandboxPlan.Translate(new TestCommand([assembly, "-class", "My.Story"], output, Buffered: true), assembly, project);
        var vstest = SandboxPlan.Translate(new TestCommand(["test", assembly, "--filter", "x"], project, Buffered: false), assembly, project);

        Assert.Equal([@"C:\Cueline\project\tests\Stories.dll", "-class", "My.Story"], application.Arguments);
        Assert.Equal(SandboxFolders.Tests, application.WorkingDirectory);
        Assert.Equal(["test", @"C:\Cueline\project\tests\Stories.dll", "--filter", "x"], vstest.Arguments);
        Assert.Equal(SandboxFolders.Project, vstest.WorkingDirectory);

        Assert.Throws<InvalidOperationException>(
            () => SandboxPlan.Translate(new TestCommand([assembly], Path.Combine(root, "elsewhere"), false), assembly, project));
    }

    /// <summary>
    /// Why: the bootstrap is the whole run inside the Sandbox. It must start only once (wsb exec is
    /// asked again while the sign-in finishes), hand the outcome back through a file written whole, tell
    /// each play what it is for and in which language, try the next command when one is refused, install
    /// in order with the given arguments, and wait for a big enough desktop only for a desktop story.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_bootstrap_starts_once_plays_each_run_and_reports_through_files()
    {
        var plays = new[]
        {
            new SandboxPlay(RunKind.Measure, null, "actions.json", [new TestCommand(["a.dll", "-class", "S"], SandboxFolders.Tests, true), new TestCommand(["a.dll", "--filter-class", "S"], SandboxFolders.Tests, false)]),
            new SandboxPlay(RunKind.Record, "pl", "timeline.json", [new TestCommand(["a.dll", "-class", "S"], SandboxFolders.Tests, true)]),
        };
        var installers = new[] { new SandboxInstaller(Path.Combine(root, "app.msi"), "/quiet"), new SandboxInstaller(Path.Combine(root, "tool.exe"), null) };
        var script = SandboxBootstrap.Script(Request(plays: plays, installers: installers, screen: (1368, 816), tools: new SandboxTools(Folder("dotnet"), null, null)));

        Assert.Contains("[IO.File]::Open($started, 'CreateNew', 'Write')", script, StringComparison.Ordinal);
        Assert.Contains("Move-Item -LiteralPath \"$result.tmp\" -Destination $result", script, StringComparison.Ordinal);
        Assert.Contains($"$code = Play '{Recording.MeasureVariableName}' $null @(", script, StringComparison.Ordinal);
        Assert.Contains($"$code = Play '{Recording.VariableName}' 'pl' @(", script, StringComparison.Ordinal);
        Assert.Contains("Arguments = @('a.dll', '--filter-class', 'S')", script, StringComparison.Ordinal);
        Assert.Contains($"if ($code -ne {TestRunner.RefusedCommandLine} -or $i -eq $commands.Count - 1) {{ break }}", script, StringComparison.Ordinal);
        Assert.Contains("Wait-Screen 1368 816", script, StringComparison.Ordinal);
        Assert.Contains($"$env:DOTNET_ROOT = '{SandboxFolders.Dotnet}'", script, StringComparison.Ordinal);
        Assert.DoesNotContain("PLAYWRIGHT_BROWSERS_PATH =", script, StringComparison.Ordinal);

        var first = script.IndexOf(@"Install 'C:\Cueline\cache\sandbox\installers\01-app.msi' '/quiet'", StringComparison.Ordinal);
        var second = script.IndexOf(@"Install 'C:\Cueline\cache\sandbox\installers\02-tool.exe' ''", StringComparison.Ordinal);

        Assert.True(first > 0 && second > first, "The installers are run in the order cueline.json lists them.");
        Assert.True(script.IndexOf("Play '", StringComparison.Ordinal) > second, "Everything is installed before the story plays.");

        // Measuring comes before recording, as it does without isolation.
        Assert.True(script.IndexOf(Recording.MeasureVariableName + "' $null", StringComparison.Ordinal)
            < script.IndexOf(Recording.VariableName + "' 'pl'", StringComparison.Ordinal));

        Assert.DoesNotContain("Wait-Screen 1", SandboxBootstrap.Script(Request()), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: every value goes into the script as a PowerShell single-quoted literal. A path with a quote
    /// or a dollar sign in it — "O'Brien", "$work" — has to stay exactly that path, never end the
    /// string or be expanded.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Values_in_the_bootstrap_are_quoted_so_nothing_is_expanded()
    {
        Assert.Equal("'O''Brien $env:x'", SandboxBootstrap.Quote("O'Brien $env:x"));

        var play = new SandboxPlay(RunKind.Record, null, "t", [new TestCommand(["it's.dll", "$x"], SandboxFolders.Tests, false)]);
        var script = SandboxBootstrap.Script(Request(plays: [play]));

        Assert.Contains("Arguments = @('it''s.dll', '$x')", script, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the staging folder is how the host and the Sandbox talk, so a signal from an earlier run
    /// must never be read as this one's: it is emptied first. The script needs a byte-order mark, or
    /// Windows PowerShell 5.1 reads it in the machine's code page; installers are copied in under names
    /// that keep their order.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Preparing_empties_the_staging_folder_and_writes_what_the_sandbox_needs()
    {
        var staging = Path.Combine(root, "cache", SandboxStaging.FolderName);
        Directory.CreateDirectory(staging);
        File.WriteAllText(Path.Combine(staging, SandboxStaging.Result), "{\"exitCode\":0}");
        File.WriteAllText(Path.Combine(staging, SandboxStaging.Started), string.Empty);

        var installer = Path.Combine(root, "setup.exe");
        File.WriteAllText(installer, "MZ");

        var request = Request(installers: [new SandboxInstaller(installer, "/S")]);
        var wsb = SandboxStaging.Prepare(staging, request, SandboxPlan.Configuration(request));

        Assert.Equal(Path.Combine(staging, SandboxStaging.Wsb), wsb);
        Assert.Null(SandboxStaging.TryReadResult(staging));
        Assert.False(SandboxStaging.HasStarted(staging));
        Assert.True(File.Exists(Path.Combine(staging, SandboxStaging.Installers, "01-setup.exe")));
        Assert.True(File.Exists(Path.Combine(staging, SandboxStaging.Config)));
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, File.ReadAllBytes(Path.Combine(staging, SandboxStaging.Bootstrap))[..3]);
        Assert.Equal("Configuration", XElement.Load(wsb).Name.LocalName);
    }

    /// <summary>
    /// Why: result.json is written by Windows PowerShell, with a byte-order mark and its own idea of
    /// how to spell a property; it has to read all the same. A file that cannot be read is an error
    /// that says so, never taken as success.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_result_is_read_as_windows_powershell_writes_it()
    {
        var result = SandboxStaging.ParseResult(
            "\uFEFF{\r\n    \"exitCode\":  0,\r\n    \"message\":  \"recorded\",\r\n    \"screen\":  { \"width\": 1920, \"height\": 1032 },\r\n" +
            "    \"plays\":  [ { \"kind\": \"record\", \"language\": null, \"exitCode\": 0 } ]\r\n}");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(new SandboxScreen(1920, 1032), result.Screen);
        Assert.Equal("record", Assert.Single(result.Plays!).Kind);

        Assert.Throws<RenderException>(() => SandboxStaging.ParseResult("{ not json"));
    }

    /// <summary>
    /// Why: the protocol end to end — the bootstrap is asked to start again and again until its
    /// started file appears, every line of its log is passed on as it comes, the result ends the wait,
    /// and the Sandbox is closed afterwards.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_run_waits_for_the_start_passes_the_log_on_and_closes_the_sandbox()
    {
        var staging = Staging();
        var launcher = new FakeLauncher();
        var clock = new FakeClock();
        using var output = new StringWriter();

        clock.At(TimeSpan.FromSeconds(25), () => File.WriteAllText(Path.Combine(staging, SandboxStaging.Started), string.Empty));
        clock.At(TimeSpan.FromSeconds(30), () => File.WriteAllText(Path.Combine(staging, SandboxStaging.Log), "started\r\nrecording\r\nhalf a li"));
        clock.At(TimeSpan.FromSeconds(40), () =>
        {
            File.AppendAllText(Path.Combine(staging, SandboxStaging.Log), "ne\r\n");
            File.WriteAllText(Path.Combine(staging, SandboxStaging.Result), "{\"exitCode\":0,\"message\":\"recorded\"}");
        });

        var session = new SandboxSession(launcher, Timeouts(), output, clock.Now, clock.Delay);
        var result = await session.RunAsync(Configuration(), "x.wsb", staging);

        Assert.Equal(0, result.ExitCode);
        Assert.True(launcher.Launched);
        Assert.True(launcher.Stopped);
        Assert.Equal(3, launcher.Kicks); // at 0 s, 10 s and 20 s; started at 25 s.
        Assert.Contains($"{SandboxSession.Prefix}recording", output.ToString(), StringComparison.Ordinal);
        Assert.Contains($"{SandboxSession.Prefix}half a line", output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: Windows runs one Sandbox at a time. Launching a second would fail somewhere inside Windows
    /// with a message about something else, so the run refuses first, says why, and launches nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_sandbox_already_open_is_refused_before_anything_is_launched()
    {
        var launcher = new FakeLauncher { Running = true };
        var session = new SandboxSession(launcher, Timeouts(), TextWriter.Null, new FakeClock().Now, _ => Task.CompletedTask);

        var refused = await Assert.ThrowsAsync<RenderException>(() => session.RunAsync(Configuration(), "x.wsb", Staging()));

        Assert.Contains("one at a time", refused.Message, StringComparison.Ordinal);
        Assert.False(launcher.Launched);
    }

    /// <summary>
    /// Why: a Sandbox that never starts the script, or a story that never ends, must not leave the
    /// command waiting for ever. Both fail with what to look at, and the Sandbox is still closed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_sandbox_that_does_not_start_or_finish_in_time_fails_and_is_closed()
    {
        var neverStarts = new FakeLauncher();
        var clock = new FakeClock();
        var session = new SandboxSession(neverStarts, Timeouts(), TextWriter.Null, clock.Now, clock.Delay);

        var notStarted = await Assert.ThrowsAsync<RenderException>(() => session.RunAsync(Configuration(), "x.wsb", Staging()));

        Assert.Contains("did not start", notStarted.Message, StringComparison.Ordinal);
        Assert.True(neverStarts.Stopped);

        var staging = Staging();
        File.WriteAllText(Path.Combine(staging, SandboxStaging.Started), string.Empty);

        var neverEnds = new FakeLauncher();
        var later = new FakeClock();
        var waiting = new SandboxSession(neverEnds, Timeouts(), TextWriter.Null, later.Now, later.Delay);

        var notFinished = await Assert.ThrowsAsync<RenderException>(() => waiting.RunAsync(Configuration(), "x.wsb", staging));

        Assert.Contains("did not finish", notFinished.Message, StringComparison.Ordinal);
        Assert.Contains(SandboxStaging.Log, notFinished.Message, StringComparison.Ordinal);
        Assert.True(neverEnds.Stopped);
    }

    /// <summary>
    /// Why: without wsb nothing on the host can close the Sandbox. When the run gives up, the person has
    /// to be told to close the window, or it stays open and the next run is refused.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Without_wsb_the_person_is_told_to_close_the_window_when_the_run_gives_up()
    {
        var processes = new FakeProcesses();
        var classic = new ClassicLauncher(processes, @"C:\Windows\System32\WindowsSandbox.exe");
        var clock = new FakeClock();
        using var output = new StringWriter();

        await Assert.ThrowsAsync<RenderException>(
            () => new SandboxSession(classic, Timeouts(), output, clock.Now, clock.Delay).RunAsync(Configuration(), @"C:\x\cueline.wsb", Staging()));

        Assert.Equal(@"C:\Windows\System32\WindowsSandbox.exe", processes.Started[0].Program);
        Assert.Equal([@"C:\x\cueline.wsb"], processes.Started[0].Arguments);
        Assert.Contains("close the Windows Sandbox window", output.ToString(), StringComparison.Ordinal);

        processes.Running.Add("WindowsSandboxClient");
        Assert.True(await classic.AnyRunningAsync());
    }

    /// <summary>
    /// Why: when the running programs cannot be read, "none open" is not known. A run that took it as
    /// such could empty the staging folder a live Sandbox is writing to, so the refusal has to come
    /// through the launcher and the check as it is, with what to do about it, and nothing may be
    /// launched or touched.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Programs_that_cannot_be_read_stop_the_run_and_leave_the_staging_folder_alone()
    {
        var refusal = new RenderException($"Cannot tell whether a Windows Sandbox is open already. {Doctor.BlockedHint}");
        var processes = new FakeProcesses { Refusal = refusal };
        var classic = new ClassicLauncher(processes, @"C:\Windows\System32\WindowsSandbox.exe");
        var staging = Staging();
        var live = Path.Combine(staging, SandboxStaging.Log);
        File.WriteAllText(live, "still recording");
        var clock = new FakeClock();
        using var output = new StringWriter();
        var session = new SandboxSession(classic, Timeouts(), output, clock.Now, clock.Delay);

        Assert.Same(refusal, await Assert.ThrowsAsync<RenderException>(() => classic.AnyRunningAsync()));
        Assert.Same(refusal, await Assert.ThrowsAsync<RenderException>(() => SandboxSession.RefuseIfOpenAsync(classic)));
        Assert.Same(refusal, await Assert.ThrowsAsync<RenderException>(() => session.RunAsync(Configuration(), @"C:\x\cueline.wsb", staging)));

        Assert.Empty(processes.Started);
        Assert.Equal([live], Directory.GetFileSystemEntries(staging));
        Assert.Equal("still recording", File.ReadAllText(live));
    }

    /// <summary>
    /// Why: with wsb, the Sandbox is started from the configuration on one line, its desktop is opened
    /// (exec needs that session, and the story is recorded on it), the bootstrap runs in the signed-in
    /// session, and the same Sandbox is stopped by its id. A start that gives no id is an error with
    /// what wsb said.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_wsb_launcher_starts_connects_runs_and_stops_one_sandbox_by_its_id()
    {
        const string id = "12345678-1234-1234-1234-1234567890ab";
        var processes = new FakeProcesses { Answers = { ["start"] = new ProcessOutcome(0, $"{{\"Id\":\"{id}\"}}") } };
        var wsb = new WsbLauncher(processes);

        await wsb.LaunchAsync(Configuration(), "x.wsb");
        await wsb.KickAsync();
        await wsb.StopAsync();

        Assert.Equal(id, wsb.Id);

        var start = processes.Ran[0].Arguments;
        Assert.Equal(["start", "--config"], start.Take(2));
        Assert.StartsWith("<Configuration>", start[2], StringComparison.Ordinal);
        Assert.DoesNotContain('\n', start[2]);

        Assert.Equal(["connect", "--id", id], processes.Started.Single().Arguments);

        var exec = processes.Ran[1].Arguments;
        Assert.Equal(["exec", "--id", id, "-c"], exec.Take(4));
        Assert.Contains("bootstrap.ps1", exec[4], StringComparison.Ordinal);
        Assert.DoesNotContain("-CloseWhenDone", exec[4], StringComparison.Ordinal);
        Assert.Equal(["-r", "ExistingLogin"], exec.Skip(5));

        Assert.Equal(["stop", "--id", id], processes.Ran[2].Arguments);

        var failing = new WsbLauncher(new FakeProcesses { Answers = { ["start"] = new ProcessOutcome(1, "Windows Sandbox is not enabled.") } });
        var refused = await Assert.ThrowsAsync<RenderException>(() => failing.LaunchAsync(Configuration(), "x.wsb"));
        Assert.Contains("not enabled", refused.Message, StringComparison.Ordinal);

        Assert.True(await new WsbLauncher(new FakeProcesses { Answers = { ["list"] = new ProcessOutcome(0, $"[{{\"Id\":\"{id}\",\"Status\":\"Running\"}}]") } }).AnyRunningAsync());
        Assert.False(await new WsbLauncher(new FakeProcesses { Answers = { ["list"] = new ProcessOutcome(0, "[]") } }).AnyRunningAsync());
    }

    /// <summary>
    /// Why: the Sandbox writes its log while the host reads it, so a read can end in the middle of a
    /// line. Only whole lines are passed on — the rest the next time — and the byte-order mark Windows
    /// PowerShell starts the file with is not part of the first line.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_log_is_passed_on_in_whole_lines()
    {
        var path = Path.Combine(root, "sandbox.log");
        var tail = new LogTail(path);

        Assert.Empty(tail.Read());

        File.WriteAllText(path, "first\r\nsec", new UTF8Encoding(true));
        Assert.Equal(["first"], tail.Read());

        File.AppendAllText(path, "ond\r\n");
        Assert.Equal(["second"], tail.Read());
        Assert.Empty(tail.Read());
    }

    /// <summary>
    /// Why: doctor has to say what isolation needs — an edition that has Windows Sandbox, the feature,
    /// virtualization, and which way Cueline starts it — print the command that switches the feature on
    /// without ever running it, and mark warnings only for a project that asks for isolation.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Doctor_says_what_isolated_recording_needs_and_never_switches_anything_on()
    {
        var off = new SandboxReadiness("Professional", SandboxFeature.Disabled, true, null, null);
        var asked = Doctor.BeforeIsolatedRecording(off, "sandbox");
        var notAsked = Doctor.BeforeIsolatedRecording(off, "none");

        Assert.Contains(asked, l => l.StartsWith("edition", StringComparison.Ordinal) && l.Contains("has Windows Sandbox", StringComparison.Ordinal));
        Assert.Contains(asked, l => l.StartsWith("sandbox feature  WARNING — off", StringComparison.Ordinal) && l.Contains(WindowsSandboxProbe.EnableCommand, StringComparison.Ordinal));
        Assert.Contains(notAsked, l => l.StartsWith("sandbox feature  off", StringComparison.Ordinal));
        Assert.DoesNotContain(notAsked, l => l.Contains("WARNING", StringComparison.Ordinal));

        var home = Doctor.BeforeIsolatedRecording(new SandboxReadiness("Core", SandboxFeature.Absent, null, null, null), "sandbox");
        Assert.Contains(home, l => l.StartsWith("edition", StringComparison.Ordinal) && l.Contains("Windows Home has no Windows Sandbox", StringComparison.Ordinal));

        var ready = Doctor.BeforeIsolatedRecording(new SandboxReadiness("Enterprise", SandboxFeature.Enabled, true, @"C:\wsb.exe", null), "sandbox");
        Assert.DoesNotContain(ready, l => l.Contains("WARNING", StringComparison.Ordinal));
        Assert.Contains(ready, l => l.StartsWith("wsb", StringComparison.Ordinal) && l.Contains(@"C:\wsb.exe", StringComparison.Ordinal));

        Assert.Equal(["isolated         not checked — recording in Windows Sandbox needs Windows"], Doctor.BeforeIsolatedRecording(null, "none"));
    }

    /// <summary>
    /// Why: an edition that could not be read is said to be unknown for that reason, whether or not the
    /// project asks for isolation — never read as Windows Home, nor as an edition without Sandbox.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("sandbox")]
    [InlineData("none")]
    public void A_refused_edition_read_is_warned_of_with_or_without_isolation(string isolation)
    {
        var refused = new SandboxReadiness(null, SandboxFeature.Unknown, null, null, null) { EditionBlocked = true };

        var lines = Doctor.BeforeIsolatedRecording(refused, isolation);

        Assert.Contains($"edition          {Doctor.ReadBlocked}", lines);
    }

    /// <summary>
    /// Why: what Windows reports has to be read exactly — Win32_OptionalFeature's install state is 1 on,
    /// 2 off, 3 absent — and an edition is supported only when Microsoft lists it: Pro, Enterprise and
    /// Education yes, Home (Core) no, anything else unknown rather than guessed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void What_windows_reports_about_the_sandbox_is_read_exactly()
    {
        Assert.Equal((SandboxFeature.Enabled, (bool?)true), WindowsSandboxProbe.ParseQuery("1\r\non\r\n"));
        Assert.Equal((SandboxFeature.Disabled, (bool?)false), WindowsSandboxProbe.ParseQuery("2\noff\n"));
        Assert.Equal((SandboxFeature.Absent, (bool?)null), WindowsSandboxProbe.ParseQuery("absent\nunknown\n"));
        Assert.Equal((SandboxFeature.Unknown, (bool?)null), WindowsSandboxProbe.ParseQuery(string.Empty));

        Assert.True(new SandboxReadiness("Professional", default, null, null, null).EditionSupported);
        Assert.True(new SandboxReadiness("EnterpriseS", default, null, null, null).EditionSupported);
        Assert.True(new SandboxReadiness("Education", default, null, null, null).EditionSupported);
        Assert.False(new SandboxReadiness("CoreSingleLanguage", default, null, null, null).EditionSupported);
        Assert.Null(new SandboxReadiness("ServerStandard", default, null, null, null).EditionSupported);
    }

    /// <summary>
    /// Why: isolation is asked for on the command line or in cueline.json; a value the code does not
    /// know must stop the run before the narration is paid for, and --isolated with --frames-only is a
    /// contradiction to say, not to guess at. The values the schema offers must be the ones accepted.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Isolation_is_asked_for_on_the_command_line_or_in_the_settings()
    {
        Assert.False(Cueline.Cli.Commands.Render.IsIsolated(asked: false, configured: null, framesOnly: false));
        Assert.False(Cueline.Cli.Commands.Render.IsIsolated(asked: false, configured: "none", framesOnly: false));
        Assert.True(Cueline.Cli.Commands.Render.IsIsolated(asked: true, configured: "none", framesOnly: false));
        Assert.True(Cueline.Cli.Commands.Render.IsIsolated(asked: false, configured: "Sandbox", framesOnly: false));
        Assert.False(Cueline.Cli.Commands.Render.IsIsolated(asked: false, configured: "sandbox", framesOnly: true));

        Assert.Throws<RenderException>(() => Cueline.Cli.Commands.Render.IsIsolated(asked: false, configured: "docker", framesOnly: false));
        Assert.Throws<RenderException>(() => Cueline.Cli.Commands.Render.IsIsolated(asked: true, configured: null, framesOnly: true));

        var offered = ConfigSchema.Nodes()["isolation"].GetProperty("enum").EnumerateArray().Select(e => e.GetString()!).ToList();

        Assert.Equal([SandboxEntry.IsolationNone, SandboxEntry.IsolationSandbox], offered);
        Assert.All(offered, value => Cueline.Cli.Commands.Render.IsIsolated(asked: false, configured: value, framesOnly: false));
    }

    /// <summary>
    /// Why: a Sandbox that reports success is not proof the story played — the same as a test run that
    /// finishes with 0. A failure inside stops the run with the message and where the log is; success
    /// without the file each play leaves behind stops it too, and nothing is cut either way.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_sandbox_run_counts_only_with_success_and_the_evidence_of_every_play()
    {
        var evidence = Path.Combine(root, "timeline.json");
        var plays = new[] { new SandboxPlay(RunKind.Record, null, evidence, []) };

        var failed = Assert.Throws<RenderException>(
            () => Isolated.Require(new SandboxResult(3, "The installer app.msi finished with exit code 1603.", null, null), plays, "My.Story", root));
        Assert.Contains("1603", failed.Message, StringComparison.Ordinal);
        Assert.Contains(SandboxStaging.Log, failed.Message, StringComparison.Ordinal);

        Assert.Throws<RenderException>(() => Isolated.Require(new SandboxResult(0, "recorded", null, null), plays, "My.Story", root));

        File.WriteAllText(evidence, "{}");
        Isolated.Require(new SandboxResult(0, "recorded", null, null), plays, "My.Story", root);
    }

    /// <summary>
    /// Why: inside the Sandbox, localhost is the Sandbox itself, so a story pointed at an application
    /// running on this machine would film an error page. The run has to warn about exactly those addresses.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void An_address_on_this_machine_is_recognised()
    {
        Assert.True(Isolated.Localhost("http://localhost:5000"));
        Assert.True(Isolated.Localhost("https://127.0.0.1/app"));
        Assert.False(Isolated.Localhost("https://example.com"));
        Assert.False(Isolated.Localhost(null));
    }

    /// <summary>
    /// Why: isolation lends this machine's .NET rather than downloading one; it has to be found where
    /// DOTNET_ROOT says, or else where dotnet on the PATH is, and isolation refused on any other system.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_dotnet_lent_is_found_and_isolation_needs_windows()
    {
        var dotnet = Folder("dotnet-root");
        var fromRoot = new FakeMachine(HostOs.Windows) { Variables = { ["DOTNET_ROOT"] = dotnet } };
        var fromPath = new FakeMachine(HostOs.Windows) { OnPath = { ["dotnet"] = Path.Combine(dotnet, "dotnet.exe") } };

        Assert.Equal(dotnet, Isolated.DotnetRoot(fromRoot));
        Assert.Equal(dotnet, Isolated.DotnetRoot(fromPath));
        Assert.Null(Isolated.DotnetRoot(new FakeMachine(HostOs.Windows)));

        var refused = await Assert.ThrowsAsync<RenderException>(
            () => Isolated.RecordAsync(null!, null!, null, measure: true, new FakeMachine(HostOs.Linux), TextWriter.Null));
        Assert.Contains("only Windows", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the bootstrap runs installers unattended, so only kinds it knows how to run that way are
    /// accepted — .exe, .msi, .ps1 — and a missing file or entry is refused on the host, before the
    /// narration is paid for, never found out minutes later inside the Sandbox.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Installers_are_refused_on_the_host_when_missing_or_of_an_unknown_kind()
    {
        var paths = ProjectPaths.Defaults(root);
        File.WriteAllText(Path.Combine(root, "app.msi"), "x");
        File.WriteAllText(Path.Combine(root, "app.msix"), "x");

        Assert.Equal(Path.Combine(root, "app.msi"), Isolated.Installer(paths, new SandboxInstallerEntry { Path = "app.msi", Args = "/quiet" }).HostPath);
        Assert.Contains(".ps1", Assert.Throws<RenderException>(() => Isolated.Installer(paths, new SandboxInstallerEntry { Path = "app.msix" })).Message, StringComparison.Ordinal);
        Assert.Contains("not a file", Assert.Throws<RenderException>(() => Isolated.Installer(paths, new SandboxInstallerEntry { Path = "gone.exe" })).Message, StringComparison.Ordinal);
        Assert.Throws<RenderException>(() => Isolated.Installer(paths, new SandboxInstallerEntry()));
    }

    /// <summary>
    /// Why: the first way of playing an xUnit application may be refused, and a refusal prints the
    /// platform's whole help. Here that output is held back; inside the Sandbox it has to be too, or
    /// the log fills with help nobody asked for. A dotnet that never ran must count as a failure, not
    /// as exit code 0.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Inside_the_sandbox_a_refusal_is_held_back_and_a_missing_dotnet_is_a_failure()
    {
        var play = new SandboxPlay(RunKind.Record, null, "t", [new TestCommand(["a.dll"], SandboxFolders.Tests, Buffered: true), new TestCommand(["a.dll", "-x"], SandboxFolders.Tests, Buffered: false)]);
        var script = SandboxBootstrap.Script(Request(plays: [play]));

        Assert.Contains("Buffered = $true; Arguments = @('a.dll')", script, StringComparison.Ordinal);
        Assert.Contains("Buffered = $false; Arguments = @('a.dll', '-x')", script, StringComparison.Ordinal);
        Assert.Contains($"if ($code -ne {TestRunner.RefusedCommandLine}) {{ foreach ($line in $held) {{ Say $line }} }}", script, StringComparison.Ordinal);
        Assert.Contains("$code = if ($null -eq $LASTEXITCODE) { -1 } else { $LASTEXITCODE }", script, StringComparison.Ordinal);
        Assert.Contains("if (-not (Get-Command dotnet", script, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the generated script is only checked as text elsewhere, and a syntax error would pass that
    /// and fail only inside a real Sandbox. Where PowerShell is installed (Windows, and GitHub's Linux
    /// runners have pwsh), its own parser reads the script and must find nothing wrong.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_bootstrap_is_valid_powershell()
    {
        var shell = PowerShellSyntax.Shell();

        if (shell is null)
            Assert.Skip("Neither pwsh nor Windows PowerShell is on this machine.");

        var plays = new[]
        {
            new SandboxPlay(RunKind.Measure, null, "a", [new TestCommand(["a.dll", "-class", "S"], SandboxFolders.Tests, true), new TestCommand(["it's.dll"], SandboxFolders.Tests, false)]),
            new SandboxPlay(RunKind.Record, "pl", "t", [new TestCommand(["a.dll"], SandboxFolders.Project, false)]),
        };
        var script = Path.Combine(root, "bootstrap.ps1");

        File.WriteAllText(script, SandboxBootstrap.Script(Request(
            plays: plays,
            installers: [new SandboxInstaller(Path.Combine(root, "a.msi"), "/quiet"), new SandboxInstaller(Path.Combine(root, "b.ps1"), null)],
            screen: (1368, 816),
            tools: new SandboxTools(Folder("dotnet"), Folder("ffmpeg"), Folder("browsers")))), new UTF8Encoding(true));

        var (exitCode, said) = await PowerShellSyntax.ParseAsync(shell, script, TestContext.Current.CancellationToken);

        Assert.True(exitCode == 0, said);
    }

    /// <summary>
    /// Why: the .wsb file is there to start the same run by hand when something goes wrong. With wsb,
    /// the configuration Cueline passes has no logon command (exec starts the script), but the file
    /// on disk must still have one, or opening it starts a Sandbox that does nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_wsb_file_on_disk_always_starts_the_run()
    {
        var staging = Path.Combine(root, "cache", SandboxStaging.FolderName);
        var request = Request(viaLogon: false);
        var configuration = SandboxPlan.Configuration(request);

        Assert.Null(configuration.LogonCommand);

        var wsb = SandboxStaging.Prepare(staging, request, configuration);

        Assert.EndsWith("-CloseWhenDone", XElement.Load(wsb).Element("LogonCommand")?.Element("Command")?.Value, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the log is read while it is written, so a read can end in the middle of a letter as well
    /// as in the middle of a line — "Zażółć" must come out whole, not with replacement characters.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_letter_split_between_two_reads_of_the_log_comes_out_whole()
    {
        var path = Path.Combine(root, "split.log");
        var tail = new LogTail(path);
        var bytes = Encoding.UTF8.GetBytes("Zażółć\r\n");
        var cut = Array.IndexOf(bytes, (byte)0xC5) + 1; // inside the two bytes of "ż"

        File.WriteAllBytes(path, bytes[..cut]);
        Assert.Empty(tail.Read());

        using (var stream = new FileStream(path, FileMode.Append))
            stream.Write(bytes, cut, bytes.Length - cut);

        Assert.Equal(["Zażółć"], tail.Read());
    }

    /// <summary>
    /// Why: winget lends ffmpeg through a link in WinGet\Links, and a link lent to the Sandbox points at
    /// a folder the Sandbox does not have. The folder lent has to be the one the program really is in.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_tool_reached_through_a_link_is_lent_from_where_it_really_is()
    {
        var real = Path.Combine(Folder("package"), "ffmpeg.exe");
        var link = Path.Combine(Folder("links"), "ffmpeg.exe");
        File.WriteAllText(real, "MZ");

        try
        {
            File.CreateSymbolicLink(link, real);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("This machine lets this user make no symbolic links.");
        }

        Assert.Equal(real, Isolated.Target(link));
        Assert.Equal(real, Isolated.Target(real));
    }

    private string Folder(string name) => Directory.CreateDirectory(Path.Combine(root, name)).FullName;

    private string Staging() => Directory.CreateDirectory(Path.Combine(root, "staging-" + Guid.NewGuid().ToString("N"))).FullName;

    private static SandboxTimeouts Timeouts()
        => new(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(10));

    private static WsbConfiguration Configuration() => new([], null, true, true, 4096);

    private SandboxRequest Request(
        SandboxTools? tools = null,
        SandboxEntry? settings = null,
        bool viaLogon = false,
        IReadOnlyList<SandboxPlay>? plays = null,
        IReadOnlyList<SandboxInstaller>? installers = null,
        (int, int)? screen = null)
    {
        var project = Path.Combine(root, "project");
        var assembly = Path.Combine(project, "bin", "Debug", "net10.0", "Stories.dll");

        return new SandboxRequest(
            ProjectPaths.Defaults(project),
            null,
            assembly,
            "checkout",
            plays ?? [],
            tools ?? new SandboxTools(null, null, null),
            installers ?? [],
            settings ?? new SandboxEntry(),
            screen,
            viaLogon);
    }

    private sealed class FakeLauncher : ISandboxLauncher
    {
        public bool Running { get; init; }

        public bool Launched { get; private set; }

        public bool Stopped { get; private set; }

        public int Kicks { get; private set; }

        public string Name => "fake";

        public bool CanStop => true;

        public Task<bool> AnyRunningAsync() => Task.FromResult(Running);

        public Task LaunchAsync(WsbConfiguration configuration, string wsbPath)
        {
            Launched = true;

            return Task.CompletedTask;
        }

        public Task KickAsync()
        {
            Kicks++;

            return Task.CompletedTask;
        }

        public Task StopAsync()
        {
            Stopped = true;

            return Task.CompletedTask;
        }
    }

    private sealed class FakeProcesses : ISandboxProcesses
    {
        public Dictionary<string, ProcessOutcome> Answers { get; } = new(StringComparer.Ordinal);

        public List<(string Program, IReadOnlyList<string> Arguments)> Ran { get; } = [];

        public List<(string Program, IReadOnlyList<string> Arguments)> Started { get; } = [];

        public HashSet<string> Running { get; } = new(StringComparer.Ordinal);

        public Task<ProcessOutcome> RunAsync(string program, IReadOnlyList<string> arguments, TimeSpan? timeout = null)
        {
            Ran.Add((program, arguments));

            return Task.FromResult(Answers.GetValueOrDefault(arguments[0]) ?? new ProcessOutcome(0, string.Empty));
        }

        public void Start(string program, IReadOnlyList<string> arguments) => Started.Add((program, arguments));

        public RenderException? Refusal { get; init; }

        public bool IsRunning(string processName) => Refusal is null ? Running.Contains(processName) : throw Refusal;
    }
}
