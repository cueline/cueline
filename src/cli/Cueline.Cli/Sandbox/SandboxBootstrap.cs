using System.Globalization;
using System.Text;

using Cueline.Artifacts;

namespace Cueline.Cli.Sandbox;

/// <summary>
/// Writes the PowerShell script that runs inside the Sandbox: it sets up the lent tools, runs the
/// installers, copies the project in, waits for a desktop big enough, plays the story, and says how
/// it went.
/// <para>
/// Windows PowerShell 5.1, because that is what a clean Windows has. Every value is written into the
/// script as a single-quoted literal, so a path with a <c>$</c> or a quote in it stays a path.
/// </para>
/// <para>
/// How the host learns the outcome (see <see cref="SandboxStaging"/>): the script creates
/// <c>started</c> first — with <c>CreateNew</c>, so a second start of the same script ends at once —
/// writes every line it has to say to <c>sandbox.log</c>, and last writes <c>result.json</c> by
/// renaming a finished file, so the host never reads half of it. <c>wsb exec</c> has no way to hand
/// back what a command printed, which is why the files are the channel.
/// </para>
/// </summary>
internal static partial class SandboxBootstrap
{
    /// <summary>The exit code with which Microsoft.Testing.Platform refuses a command line: the next command is tried.</summary>
    private const int Refused = TestRunner.RefusedCommandLine;

    /// <summary>
    /// The command that runs the script inside the Sandbox, for <c>wsb exec</c> or the logon command.
    /// </summary>
    /// <param name="closeWhenDone">Shut the Sandbox down at the end — when nothing on the host can stop it.</param>
    public static string Command(bool closeWhenDone)
        => $"powershell.exe -NoProfile -ExecutionPolicy Bypass -File {SandboxFolders.In(SandboxFolders.Staging, SandboxStaging.Bootstrap)}"
            + (closeWhenDone ? " -CloseWhenDone" : string.Empty);

    /// <summary>The script, for the plays, tools and installers of <paramref name="request"/>.</summary>
    public static string Script(SandboxRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var s = new StringBuilder();

        s.AppendLine("# Written by Cueline for one recording in Windows Sandbox. It runs inside the Sandbox and nowhere else.");
        s.AppendLine("param([switch]$CloseWhenDone)");
        s.AppendLine();
        s.AppendLine("$ErrorActionPreference = 'Stop'");
        s.AppendLine(CultureInfo.InvariantCulture, $"$staging = {Quote(SandboxFolders.Staging)}");
        s.AppendLine(CultureInfo.InvariantCulture, $"$log = Join-Path $staging {Quote(SandboxStaging.Log)}");
        s.AppendLine(CultureInfo.InvariantCulture, $"$started = Join-Path $staging {Quote(SandboxStaging.Started)}");
        s.AppendLine(CultureInfo.InvariantCulture, $"$result = Join-Path $staging {Quote(SandboxStaging.Result)}");
        s.AppendLine("$plays = @()");

        if (request.IsQueue)
        {
            s.AppendLine(CultureInfo.InvariantCulture, $"$stories = Join-Path $staging {Quote(SandboxStaging.Stories)}");
            s.AppendLine(CultureInfo.InvariantCulture, $"$stop = Join-Path $staging {Quote(SandboxStaging.Stop)}");
            s.AppendLine(CultureInfo.InvariantCulture, $"$between = {(request.BetweenStories is null ? "$null" : $"Join-Path $staging {Quote(SandboxStaging.Between)}")}");
            s.AppendLine(CultureInfo.InvariantCulture, $"$stopOnError = ${(request.StopOnError ? "true" : "false")}");
        }

        s.AppendLine();
        s.AppendLine(Functions);

        if (request.IsQueue)
            s.AppendLine(QueueFunctions);

        s.AppendLine();
        s.AppendLine("# One run per Sandbox: wsb exec may be asked again while the sign-in is still finishing.");
        s.AppendLine("try { [IO.File]::Open($started, 'CreateNew', 'Write').Dispose() } catch { exit 0 }");
        s.AppendLine();
        s.AppendLine("try {");
        s.AppendLine("    Say 'started'");
        s.AppendLine("    Say-Account");

        Tools(s, request.Tools);
        MachineVariables(s, request.Settings.Env);
        Fonts(s, request.Fonts ?? []);
        Installers(s, request.Installers);

        s.AppendLine();
        s.AppendLine("    Say 'copying the tests in'");
        s.AppendLine(CultureInfo.InvariantCulture, $"    New-Item -ItemType Directory -Force -Path {Quote(SandboxFolders.Project)} | Out-Null");
        s.AppendLine(CultureInfo.InvariantCulture, $"    Copy-Item -LiteralPath (Join-Path $staging {Quote(SandboxStaging.Config)}) -Destination {Quote(SandboxFolders.In(SandboxFolders.Project, ProjectConfig.FileName))} -Force");
        s.AppendLine(CultureInfo.InvariantCulture, $"    robocopy {Quote(SandboxFolders.TestsIn)} {Quote(SandboxFolders.Tests)} /E /NFL /NDL /NJH /NJS /NP | Out-Null");
        s.AppendLine("    if ($LASTEXITCODE -ge 8) { throw \"Copying the tests into the Sandbox failed: robocopy exit code $LASTEXITCODE.\" }");

        if (request.Screen is { } screen)
        {
            s.AppendLine();
            s.AppendLine(CultureInfo.InvariantCulture, $"    Wait-Screen {Number(screen.Width)} {Number(screen.Height)}");
        }

        if (request.IsQueue)
        {
            Queue(s, request.Stories!);

            return Close(s);
        }

        foreach (var play in request.Plays)
        {
            var kind = play.Kind.ToString().ToLowerInvariant();
            var language = play.Language is null ? "$null" : Quote(play.Language);

            s.AppendLine();
            s.AppendLine(CultureInfo.InvariantCulture, $"    Say {Quote($"{Verb(play.Kind)}{(play.Language is null ? string.Empty : $"  [{play.Language}]")}")}");
            s.AppendLine(CultureInfo.InvariantCulture, $"    $code = Play {Quote(Variable(play.Kind))} {language} @(");

            foreach (var command in play.Commands)
                s.AppendLine(CultureInfo.InvariantCulture, $"        @{{ Directory = {Quote(command.WorkingDirectory)}; Buffered = ${(command.Buffered ? "true" : "false")}; Arguments = @({string.Join(", ", command.Arguments.Select(Quote))}) }}");

            s.AppendLine("    )");
            s.AppendLine(CultureInfo.InvariantCulture, $"    $plays += [ordered]@{{ kind = {Quote(kind)}; language = {language}; exitCode = $code }}");
            s.AppendLine(CultureInfo.InvariantCulture, $"    if ($code -ne 0) {{ Finish $code \"the {Verb(play.Kind)} run finished with exit code $code.\"; return }}");
        }

        s.AppendLine();
        s.AppendLine("    Finish 0 'recorded'");

        return Close(s);
    }

    /// <summary>The end every script has: a failure said and reported, and the Sandbox shut down when nothing on the host can.</summary>
    private static string Close(StringBuilder s)
    {
        s.AppendLine("}");
        s.AppendLine("catch {");
        s.AppendLine("    Say \"failed: $_\"");
        s.AppendLine("    Finish 1 \"$_\"");
        s.AppendLine("}");
        s.AppendLine("finally {");
        s.AppendLine("    if ($CloseWhenDone) { shutdown.exe /s /t 5 }");
        s.AppendLine("}");

        return s.ToString().ReplaceLineEndings("\r\n");
    }

    /// <summary>
    /// A queue: every story in turn, each with its own result in <c>stories/</c>. A story that fails
    /// does not end the queue (unless <c>--stop-on-error</c>); the <c>stop</c> file this machine
    /// writes ends it before the next story. The setup above — tools, fonts, installers, the tests
    /// copied in — was done once for all of them.
    /// </summary>
    private static void Queue(StringBuilder s, IReadOnlyList<SandboxStory> stories)
    {
        s.AppendLine();
        s.AppendLine("    $queue = @(");

        foreach (var story in stories)
        {
            s.AppendLine(CultureInfo.InvariantCulture, $"        @{{ Slug = {Quote(story.Slug)}; Plays = @(");

            foreach (var play in story.Plays)
            {
                var language = play.Language is null ? "$null" : Quote(play.Language);

                s.AppendLine(
                    CultureInfo.InvariantCulture,
                    $"            @{{ Kind = {Quote(play.Kind.ToString().ToLowerInvariant())}; Variable = {Quote(Variable(play.Kind))}; " +
                    $"Language = {language}; Verb = {Quote(Verb(play.Kind))}; Commands = @(");

                foreach (var command in play.Commands)
                    s.AppendLine(CultureInfo.InvariantCulture, $"                @{{ Directory = {Quote(command.WorkingDirectory)}; Buffered = ${(command.Buffered ? "true" : "false")}; Arguments = @({string.Join(", ", command.Arguments.Select(Quote))}) }}");

                s.AppendLine("            ) }");
            }

            s.AppendLine("        ) }");
        }

        s.AppendLine("    )");
        s.AppendLine("    $recorded = Play-Queue $queue");
        s.AppendLine("    Finish 0 \"$recorded of $($queue.Count) film(s) recorded\"");
    }

    /// <summary>The environment variable that tells the story what kind of run this is.</summary>
    public static string Variable(RunKind kind) => kind switch
    {
        RunKind.Measure => Cueline.Recording.MeasureVariableName,
        RunKind.Frames => Cueline.Recording.FramesVariableName,
        _ => Cueline.Recording.VariableName,
    };

    /// <summary>
    /// A PowerShell single-quoted literal: nothing in it is expanded, and a quote is doubled — the
    /// typographic ones too (U+2018 to U+201B), which PowerShell also reads as single quotes.
    /// </summary>
    public static string Quote(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var quoted = new StringBuilder(value.Length + 2).Append('\'');

        foreach (var c in value)
        {
            quoted.Append(c);

            if (IsSingleQuote(c))
                quoted.Append(c);
        }

        return quoted.Append('\'').ToString();
    }

    /// <summary>Whether PowerShell reads a character as a single quote: <c>'</c>, ‘, ’, ‚ or ‛.</summary>
    private static bool IsSingleQuote(char c) => c is '\'' or '‘' or '’' or '‚' or '‛';

    private static string Verb(RunKind kind) => kind switch
    {
        RunKind.Measure => "measuring",
        RunKind.Frames => "stills",
        _ => "recording",
    };

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static void Tools(StringBuilder s, SandboxTools tools)
    {
        s.AppendLine("    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'");
        s.AppendLine("    $env:DOTNET_NOLOGO = '1'");
        s.AppendLine("    $env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'");

        // For this script and everything it starts, and for the whole machine too: an application the
        // story starts by its own .exe (an apphost) looks for its runtime in DOTNET_ROOT, and one started
        // any other way than from the story's process still has to find it.
        if (tools.Dotnet is not null)
        {
            s.AppendLine(CultureInfo.InvariantCulture, $"    $env:DOTNET_ROOT = {Quote(SandboxFolders.Dotnet)}");
            s.AppendLine(CultureInfo.InvariantCulture, $"    $env:PATH = {Quote(SandboxFolders.Dotnet + ";")} + $env:PATH");
            s.AppendLine(CultureInfo.InvariantCulture, $"    Set-MachineVariable 'DOTNET_ROOT' {Quote(SandboxFolders.Dotnet)} -Soft");
            s.AppendLine(CultureInfo.InvariantCulture, $"    Add-MachinePath {Quote(SandboxFolders.Dotnet)}");
        }

        if (tools.Ffmpeg is not null)
        {
            s.AppendLine(CultureInfo.InvariantCulture, $"    $env:PATH = {Quote(SandboxFolders.Ffmpeg + ";")} + $env:PATH");
            s.AppendLine(CultureInfo.InvariantCulture, $"    Add-MachinePath {Quote(SandboxFolders.Ffmpeg)}");
        }

        if (tools.Browsers is not null)
            s.AppendLine(CultureInfo.InvariantCulture, $"    $env:PLAYWRIGHT_BROWSERS_PATH = {Quote(SandboxFolders.Browsers)}");

        s.AppendLine(CultureInfo.InvariantCulture, $"    Set-MachineVariable {Quote(Cueline.Artifacts.ContractEnvironment.Sandbox)} '1' -Soft");
        s.AppendLine("    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'There is no dotnet in the Sandbox: the .NET lent from the host was not found.' }");
    }

    /// <summary>
    /// <c>"sandbox.env"</c>: each variable for the whole machine and for this script, before the fonts
    /// and the installers, so they and the story see it. Writing the machine's environment needs an
    /// administrator — the Sandbox's own user is one — and a run that is not is stopped with that said.
    /// </summary>
    private static void MachineVariables(StringBuilder s, IReadOnlyDictionary<string, string>? variables)
    {
        if (variables is not { Count: > 0 })
            return;

        s.AppendLine();
        s.AppendLine("    Require-Administrator 'setting \"sandbox.env\" for the whole machine'");

        foreach (var (name, value) in variables.OrderBy(v => v.Key, StringComparer.Ordinal))
            s.AppendLine(CultureInfo.InvariantCulture, $"    Set-MachineVariable {Quote(name)} {Quote(value ?? string.Empty)}");
    }

    /// <summary>
    /// The fonts of <c>"requires.fonts"</c>, installed before anything runs, then announced, so a
    /// program started afterwards draws in them: for every user (Windows' font folder, HKLM) when the
    /// bootstrap is an administrator, otherwise for the Sandbox's user (its own font folder, HKCU).
    /// A font already there is left alone, and one that cannot be installed is a warning in the log,
    /// never the end of the run — a recording in a fallback face is still better found out on film.
    /// </summary>
    private static void Fonts(StringBuilder s, IReadOnlyList<SandboxFont> fonts)
    {
        if (fonts.Count == 0)
            return;

        s.AppendLine();

        foreach (var font in fonts)
            s.AppendLine(CultureInfo.InvariantCulture, $"    Install-Font {Quote(SandboxFolders.In(SandboxFolders.Fonts, font.StagedName))} {Quote(font.Name)}");

        s.AppendLine("    Announce-Fonts");
    }

    private static void Installers(StringBuilder s, IReadOnlyList<SandboxInstaller> installers)
    {
        for (var i = 0; i < installers.Count; i++)
        {
            var staged = SandboxFolders.In(SandboxFolders.In(SandboxFolders.Staging, SandboxStaging.Installers), installers[i].StagedName(i));

            s.AppendLine(CultureInfo.InvariantCulture, $"    Install {Quote(staged)} {Quote(installers[i].Args ?? string.Empty)}");
        }
    }
}
