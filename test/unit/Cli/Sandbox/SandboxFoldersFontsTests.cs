using System.Text;
using System.Xml.Linq;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Cli.Sandbox;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// What a desktop project brings into Windows Sandbox besides Cueline's own folders: its folders
/// (<c>"sandbox.folders"</c>), its environment (<c>"sandbox.env"</c>), the fonts of
/// <c>"requires.fonts"</c>, and <c>.reg</c> files among the installers — checked as the generated
/// <c>.wsb</c> and bootstrap text, without a Sandbox.
/// </summary>
public sealed class SandboxFoldersFontsTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public SandboxFoldersFontsTests() => Directory.CreateDirectory(root);

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Why: a desktop project's tests name their data and their application by absolute paths
    /// (C:\MyStudio\_Tests\Source, a Release folder used without an installer). Shared at the same
    /// path inside the Sandbox, that code keeps working unchanged; shared read-only unless the project
    /// asks for write access, so nothing in the Sandbox changes them; and only mapped, never copied, so
    /// a folder of 20 GB costs nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_projects_folders_are_mapped_read_only_and_at_the_same_path_unless_told_otherwise()
    {
        var data = Folder("data");
        var app = Folder("app");
        var paths = ProjectPaths.Defaults(root);

        var shared = SandboxPlan.SharedFolders(paths,
        [
            new SandboxFolderEntry { Host = data, Sandbox = @"C:\Data\Source" },
            new SandboxFolderEntry { Host = "app", Sandbox = @"c:/Apps/Shop/", Write = true },
        ]);

        Assert.Equal(new MappedFolder(data, @"C:\Data\Source", ReadOnly: true), shared[0]);
        Assert.Equal(new MappedFolder(app, @"C:\Apps\Shop", ReadOnly: false), shared[1]);

        var request = Request() with { Shared = shared };
        var xml = XElement.Parse(SandboxPlan.Configuration(request).ToXml());
        var mapped = xml.Element("MappedFolders")!.Elements("MappedFolder")
            .Select(f => (Host: f.Element("HostFolder")!.Value, Inside: f.Element("SandboxFolder")!.Value, ReadOnly: f.Element("ReadOnly")!.Value))
            .ToList();

        Assert.Contains((data, @"C:\Data\Source", "true"), mapped);
        Assert.Contains((app, @"C:\Apps\Shop", "false"), mapped);

        // Mapped, not copied: the bootstrap never names the folders.
        var script = SandboxBootstrap.Script(request);
        Assert.DoesNotContain(@"C:\Data\Source", script, StringComparison.Ordinal);
        Assert.DoesNotContain(@"C:\Apps\Shop", script, StringComparison.Ordinal);

        // Left out, null or blank: the same path as on this machine.
        Assert.Equal(@"C:\MyStudio\_Tests\Source", SandboxPlan.WindowsPath(SandboxPlan.Asked(@"C:\MyStudio\_Tests\Source", null)));
        Assert.Equal(@"C:\MyStudio\_Tests\Source", SandboxPlan.WindowsPath(SandboxPlan.Asked(@"C:\MyStudio\_Tests\Source\", " ")));
        Assert.Equal(@"C:\App", SandboxPlan.Asked(@"C:\MyStudio\Release", @"C:\App"));
        Assert.True(new SandboxFolderEntry().Sandbox is null && !new SandboxFolderEntry().Write);
    }

    /// <summary>
    /// Why: Windows Sandbox does not start with a shared folder missing, and a folder mapped over
    /// Cueline's own (C:\Cueline), over Windows, onto a drive the Sandbox does not have, or twice onto
    /// one place would break the run minutes later inside the Sandbox. Each is refused on the host,
    /// before the narration is paid for, naming the entry.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_projects_folders_are_refused_on_the_host_when_they_cannot_be_mapped()
    {
        var paths = ProjectPaths.Defaults(root);
        var data = Folder("data");
        var other = Folder("other");

        string Refused(params SandboxFolderEntry[] entries)
            => Assert.Throws<RenderException>(() => SandboxPlan.SharedFolders(paths, entries)).Message;

        Assert.Contains("gone", Refused(new SandboxFolderEntry { Host = "gone", Sandbox = @"C:\Gone" }), StringComparison.Ordinal);
        Assert.Contains("without a \"host\"", Refused(new SandboxFolderEntry { Sandbox = @"C:\X" }), StringComparison.Ordinal);
        Assert.Contains("not an absolute Windows path", Refused(new SandboxFolderEntry { Host = data, Sandbox = @"Data\Source" }), StringComparison.Ordinal);
        Assert.Contains("not an absolute Windows path", Refused(new SandboxFolderEntry { Host = data, Sandbox = @"C:\Data\..\Cueline" }), StringComparison.Ordinal);
        Assert.Contains("only a C: drive", Refused(new SandboxFolderEntry { Host = data, Sandbox = @"D:\Data" }), StringComparison.Ordinal);
        Assert.Contains("Cueline's own", Refused(new SandboxFolderEntry { Host = data, Sandbox = @"C:\Cueline\in\data" }), StringComparison.Ordinal);
        Assert.Contains("Cueline's own", Refused(new SandboxFolderEntry { Host = data, Sandbox = @"c:\cueline" }), StringComparison.Ordinal);
        Assert.Contains("Cueline's own", Refused(new SandboxFolderEntry { Host = data, Sandbox = @"C:\" }), StringComparison.Ordinal);
        Assert.Contains("inside Windows", Refused(new SandboxFolderEntry { Host = data, Sandbox = @"C:\Windows\Fonts" }), StringComparison.Ordinal);
        Assert.Contains(
            "would both appear at C:\\data",
            Refused(new SandboxFolderEntry { Host = data, Sandbox = @"C:\Data" }, new SandboxFolderEntry { Host = other, Sandbox = @"c:\data\" }),
            StringComparison.Ordinal);

        // A name that merely begins like Cueline's folder is a folder of its own.
        Assert.Single(SandboxPlan.SharedFolders(paths, [new SandboxFolderEntry { Host = data, Sandbox = @"C:\CuelineData" }]));
    }

    /// <summary>
    /// Why: a film drawn in a fallback face looks wrong and fails nothing, and a clean Sandbox has none
    /// of the fonts installed on this machine. Every font file of "requires.fonts" found here — in the
    /// registry for every user or for this one, or loose in the per-user folder — is copied into the
    /// staging folder and installed inside before any installer runs or the story plays: for every user
    /// (Windows' font folder, HKLM) as an administrator, otherwise for the Sandbox's user (its own font
    /// folder, HKCU), and loaded into the session either way.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_required_fonts_are_copied_in_and_installed_for_every_user_before_anything_runs()
    {
        var windowsFonts = Folder("WindowsFonts");
        var userFonts = Folder("UserFonts");
        var found = InstalledFonts.FilesFor(
            ["Inter", "Fira Code"],
            [
                ("Inter Bold (TrueType)", "Inter-Bold.ttf"),
                ("Arial (TrueType)", "arial.ttf"),
                ("Fira Code Regular (OpenType)", Path.Combine(userFonts, "FiraCode-Regular.otf")),
                ("Inter Web (TrueType)", "Inter.woff2"),
            ],
            windowsFonts,
            [Path.Combine(userFonts, "InterDisplay.ttf"), Path.Combine(userFonts, "FiraCode-Regular.otf")]);

        Assert.Equal(
            [
                new FontFile("Inter", Path.Combine(windowsFonts, "Inter-Bold.ttf"), "Inter Bold (TrueType)"),
                new FontFile("Fira Code", Path.Combine(userFonts, "FiraCode-Regular.otf"), "Fira Code Regular (OpenType)"),
                new FontFile("Inter", Path.Combine(userFonts, "InterDisplay.ttf"), "InterDisplay (TrueType)"),
            ],
            found);

        foreach (var each in found)
            File.WriteAllText(each.Path, "font");

        var machine = new FakeMachine(HostOs.Windows) { InstalledFonts = ["Inter Bold", "Fira Code Regular"], FontFileList = [.. found] };
        var fonts = Isolated.Fonts(["Inter", "Fira Code", " "], machine);

        Assert.Equal(3, fonts.Count);

        var installer = Path.Combine(root, "setup.exe");
        File.WriteAllText(installer, "MZ");

        var staging = Path.Combine(root, "cache", SandboxStaging.FolderName);
        var request = Request() with { Fonts = fonts, Installers = [new SandboxInstaller(installer, "/S")] };

        SandboxStaging.Prepare(staging, request, SandboxPlan.Configuration(request));

        Assert.True(File.Exists(Path.Combine(staging, SandboxStaging.Fonts, "Inter-Bold.ttf")));
        Assert.True(File.Exists(Path.Combine(staging, SandboxStaging.Fonts, "FiraCode-Regular.otf")));

        var script = File.ReadAllText(Path.Combine(staging, SandboxStaging.Bootstrap));
        var font = script.IndexOf(@"Install-Font 'C:\Cueline\cache\sandbox\fonts\Inter-Bold.ttf' 'Inter Bold (TrueType)'", StringComparison.Ordinal);

        Assert.True(font > 0, "Each font is installed under the name the host registers it with.");
        Assert.Contains(@"Install-Font 'C:\Cueline\cache\sandbox\fonts\FiraCode-Regular.otf' 'Fira Code Regular (OpenType)'", script, StringComparison.Ordinal);
        Assert.Contains("$folder = Join-Path $env:windir 'Fonts'", script, StringComparison.Ordinal);
        Assert.Contains(@"HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts", script, StringComparison.Ordinal);
        Assert.Contains(@"$folder = Join-Path $env:LOCALAPPDATA 'Microsoft\Windows\Fonts'", script, StringComparison.Ordinal);
        Assert.Contains(@"HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Fonts", script, StringComparison.Ordinal);
        Assert.Contains("AddFontResource($target)", script, StringComparison.Ordinal);
        Assert.True(script.IndexOf("    Announce-Fonts", StringComparison.Ordinal) > font);
        Assert.True(script.IndexOf(@"Install 'C:\Cueline\cache\sandbox\installers\01-setup.exe'", StringComparison.Ordinal) > font, "Fonts come before the installers.");

        // No fonts asked for: nothing about fonts in the script.
        Assert.DoesNotContain("    Install-Font ", SandboxBootstrap.Script(Request()), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a font missing on this machine is the check before the render's to report, with its fix.
    /// One this machine has without a file Windows can install (a .woff only), or a machine that cannot
    /// say which files hold its fonts, must not stop a recording that worked before — it is said as a
    /// warning, naming the font, because the Sandbox may draw it in another face.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_required_font_whose_files_are_not_found_is_a_warning_and_a_missing_one_left_to_the_precheck()
    {
        var installedWithoutFiles = new FakeMachine(HostOs.Windows) { InstalledFonts = ["Inter Bold"], FontFileList = [] };
        var warnings = new List<string>();

        Assert.Empty(Isolated.Fonts(["Inter"], installedWithoutFiles, warnings));
        Assert.Contains("\"Inter\"", Assert.Single(warnings), StringComparison.Ordinal);

        var missing = new FakeMachine(HostOs.Windows) { InstalledFonts = [], FontFileList = [] };
        warnings.Clear();

        Assert.Empty(Isolated.Fonts(["Inter"], missing, warnings));
        Assert.Empty(warnings);
        Assert.Empty(Isolated.Fonts([], installedWithoutFiles, warnings));

        // A machine that cannot say which fonts it has, or which files hold them: a warning, never a failure.
        Assert.Empty(Isolated.Fonts(["Inter"], new FakeMachine(HostOs.Windows) { InstalledFonts = null, FontFileList = [] }, warnings));
        Assert.Contains("\"Inter\"", Assert.Single(warnings), StringComparison.Ordinal);
        warnings.Clear();
        Assert.Empty(Isolated.Fonts(["Inter"], new FakeMachine(HostOs.Windows) { InstalledFonts = ["Inter"] }, warnings));
        Assert.Contains("cannot be asked", Assert.Single(warnings), StringComparison.Ordinal);

        // Every kind that counts as installed is either installable or one the warning covers.
        Assert.All(InstalledFonts.InstallableKinds, kind => Assert.Contains(kind, InstalledFonts.FileKinds));
    }

    /// <summary>
    /// Why: fonts whose files may not be read must not stop an isolated run: none is installed, and one
    /// warning says the read was refused, probably by an assistant's sandbox.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_refused_font_read_installs_none_and_warns_once_of_the_sandbox()
    {
        var warnings = new List<string>();

        Assert.Empty(Isolated.Fonts(["Inter"], new FakeMachine(HostOs.Windows) { FontReadRefused = true }, warnings));

        var warning = Assert.Single(warnings);
        Assert.Contains("was blocked", warning, StringComparison.Ordinal);
        Assert.Contains("sandbox", warning, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: an isolated run whose font read was refused has to say what doctor says, in the same words:
    /// what blocked it and that the owner is to be asked to run Cueline outside the sandbox.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_warning_about_blocked_fonts_carries_the_advice_doctor_gives()
    {
        var warnings = new List<string>();

        Isolated.Fonts(["Inter"], new FakeMachine(HostOs.Windows) { FontReadRefused = true }, warnings);

        Assert.Contains(Doctor.BlockedHint, Assert.Single(warnings), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a desktop application is often set up by registry settings rather than an installer. A
    /// .reg file is a fourth kind of installer, imported with reg import and taking no arguments;
    /// arguments given to one are refused on the host, not silently dropped.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_reg_file_is_an_installer_imported_with_reg_import()
    {
        var paths = ProjectPaths.Defaults(root);
        File.WriteAllText(Path.Combine(root, "settings.reg"), "Windows Registry Editor Version 5.00");

        Assert.Equal(Path.Combine(root, "settings.reg"), Isolated.Installer(paths, new SandboxInstallerEntry { Path = "settings.reg" }).HostPath);
        Assert.Contains("takes none", Assert.Throws<RenderException>(() => Isolated.Installer(paths, new SandboxInstallerEntry { Path = "settings.reg", Args = "/f" })).Message, StringComparison.Ordinal);

        var script = SandboxBootstrap.Script(Request() with { Installers = [new SandboxInstaller(Path.Combine(root, "settings.reg"), null)] });

        Assert.Contains("} elseif ($extension -eq '.reg') {", script, StringComparison.Ordinal);
        Assert.Contains("Start-Process reg.exe -ArgumentList \"import `\"$path`\"\" -PassThru", script, StringComparison.Ordinal);
        Assert.Contains(@"Install 'C:\Cueline\cache\sandbox\installers\01-settings.reg' ''", script, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the person's own environment stays on their machine; what the application needs in the
    /// Sandbox is named in "sandbox.env" and set for the whole machine — and for the bootstrap, so the
    /// installers and the story inherit it — before any installer runs. PATH is refused: set for the
    /// whole machine it would replace the Sandbox's own.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_projects_environment_is_set_for_the_whole_machine_before_the_installers()
    {
        var installer = Path.Combine(root, "setup.exe");
        var request = Request(new SandboxEntry { Env = new() { ["SHOP_DATA"] = @"C:\Data\O'Brien", ["A_FIRST"] = "1" } })
            with { Installers = [new SandboxInstaller(installer, null)] };
        var script = SandboxBootstrap.Script(request);

        var admin = script.IndexOf("    Require-Administrator 'setting \"sandbox.env\"", StringComparison.Ordinal);
        var first = script.IndexOf("    Set-MachineVariable 'A_FIRST' '1'\r\n", StringComparison.Ordinal);
        var second = script.IndexOf(@"    Set-MachineVariable 'SHOP_DATA' 'C:\Data\O''Brien'", StringComparison.Ordinal);
        var install = script.IndexOf("    Install '", StringComparison.Ordinal);

        Assert.True(admin > 0 && first > admin && second > first && install > second, script);
        Assert.Contains("[Environment]::SetEnvironmentVariable($name, $value, 'Machine')", script, StringComparison.Ordinal);
        Assert.Contains("[Environment]::SetEnvironmentVariable($name, $value, 'Process')", script, StringComparison.Ordinal);

        Isolated.MachineVariables(new Dictionary<string, string> { ["SHOP_DATA"] = "x" });
        Assert.Contains("PATH", Assert.Throws<RenderException>(() => Isolated.MachineVariables(new Dictionary<string, string> { ["Path"] = "x" })).Message, StringComparison.Ordinal);
        Assert.Throws<RenderException>(() => Isolated.MachineVariables(new Dictionary<string, string> { ["A=B"] = "x" }));
        Assert.DoesNotContain("Require-Administrator 'setting", SandboxBootstrap.Script(Request()), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: an application the story starts by its own .exe (an apphost, a WPF app on the .NET 8
    /// Desktop Runtime) finds its runtime through DOTNET_ROOT or the machine's PATH, not through the
    /// bootstrap's own process. The lent .NET — the whole dotnet root, shared runtimes included — is
    /// set for the whole machine, and CUELINE_SANDBOX=1 tells the story and the application where they
    /// run. The bootstrap says which account it runs as and whether it is an administrator.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_lent_dotnet_and_cueline_sandbox_are_set_for_the_whole_machine()
    {
        var dotnet = Folder("dotnet");
        var script = SandboxBootstrap.Script(Request() with { Tools = new SandboxTools(dotnet, Folder("ffmpeg"), null) });

        Assert.Contains($"    Set-MachineVariable 'DOTNET_ROOT' '{SandboxFolders.Dotnet}' -Soft", script, StringComparison.Ordinal);
        Assert.Contains($"    Add-MachinePath '{SandboxFolders.Dotnet}'", script, StringComparison.Ordinal);
        Assert.Contains($"    Add-MachinePath '{SandboxFolders.Ffmpeg}'", script, StringComparison.Ordinal);
        Assert.Contains($"    Set-MachineVariable '{ContractEnvironment.Sandbox}' '1' -Soft", script, StringComparison.Ordinal);
        Assert.Equal("CUELINE_SANDBOX", ContractEnvironment.Sandbox);
        Assert.Contains("    Say-Account", script, StringComparison.Ordinal);

        // The whole dotnet root is lent — the folder dotnet.exe is in, which holds shared\ with every runtime.
        var lent = Assert.Single(SandboxPlan.Folders(Request() with { Tools = new SandboxTools(dotnet, null, null) }), f => f.SandboxFolder == SandboxFolders.Dotnet);
        Assert.Equal(dotnet, lent.HostFolder);
        Assert.True(lent.ReadOnly);
    }

    /// <summary>
    /// Why: the folders and the environment are about the machine the films are made on, not about
    /// one film; a line or a story's [CuelineSetting] must not change them, and the editor must know
    /// both keys.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Sandbox_folders_and_env_are_read_from_the_file_for_the_whole_project()
    {
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """
            {
              "sandbox": {
                "folders": [ { "host": "C:\\Data\\Source" }, { "host": "app", "sandbox": "C:\\App", "write": true } ],
                "env": { "SHOP_MODE": "demo" }
              }
            }
            """);

        var config = ProjectConfig.Load(root);

        Assert.Equal(@"C:\Data\Source", config.Sandbox.Folders[0].Host);
        Assert.Null(config.Sandbox.Folders[0].Sandbox);
        Assert.False(config.Sandbox.Folders[0].Write);
        Assert.Equal(@"C:\App", config.Sandbox.Folders[1].Sandbox);
        Assert.True(config.Sandbox.Folders[1].Write);
        Assert.Equal("demo", config.Sandbox.Env["SHOP_MODE"]);

        Assert.Equal(SettingReach.Project, ConfigKeys.Find("sandbox.folders")!.Reach);
        Assert.Equal(SettingReach.Project, ConfigKeys.Find("sandbox.env")!.Reach);
        Assert.False(ConfigKeys.Find("sandbox.env.SHOP_MODE")!.PerLine);
        Assert.True(ConfigKeys.Find("sandbox.installers")!.PerStory);
    }

    /// <summary>
    /// Why: the generated script is otherwise only checked as text, and a syntax error in the new
    /// functions (fonts, machine variables, .reg) would pass that and fail only inside a real Sandbox.
    /// Where PowerShell is installed, its own parser reads a script using all of them.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_bootstrap_with_folders_fonts_env_and_reg_is_valid_powershell()
    {
        var shell = PowerShellSyntax.Shell();

        if (shell is null)
            Assert.Skip("Neither pwsh nor Windows PowerShell is on this machine.");

        var request = Request(new SandboxEntry { Env = new() { ["X"] = "it's $x" } }) with
        {
            Tools = new SandboxTools(Folder("dotnet"), Folder("ffmpeg"), null),
            Fonts = [new SandboxFont(Path.Combine(root, "Inter.ttf"), "Inter (TrueType)")],
            Installers = [new SandboxInstaller(Path.Combine(root, "a.reg"), null), new SandboxInstaller(Path.Combine(root, "b.msi"), "/quiet")],
            Shared = [new MappedFolder(Folder("data"), @"C:\Data", ReadOnly: true)],
        };
        var script = Path.Combine(root, "bootstrap.ps1");

        File.WriteAllText(script, SandboxBootstrap.Script(request), new UTF8Encoding(true));

        var (exitCode, said) = await PowerShellSyntax.ParseAsync(shell, script, TestContext.Current.CancellationToken);

        Assert.True(exitCode == 0, said);
    }

    /// <summary>
    /// Why: "requires.fonts": ["Segoe UI"] matches Windows' own fonts (and Segoe UI Emoji by prefix).
    /// Copied over the Sandbox's own files — owned by TrustedInstaller — they failed with "Access
    /// denied" and took a run that worked before down with them. Files in this machine's Windows font
    /// folder are never staged (the Sandbox runs the same Windows build, so they are there already);
    /// inside, a font already there is left alone, and one that cannot be installed is a warning in the
    /// log, never the end of the run.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Windows_own_fonts_are_not_copied_and_a_font_that_cannot_be_installed_does_not_end_the_run()
    {
        var windowsFonts = Folder("Windows-Fonts");
        var userFonts = Folder("User-Fonts");
        var segoe = Path.Combine(windowsFonts, "segoeui.ttf");
        var emoji = Path.Combine(windowsFonts, "seguiemj.ttf");
        var brand = Path.Combine(userFonts, "SegoeUIBrand.ttf");

        foreach (var file in new[] { segoe, emoji, brand })
            File.WriteAllText(file, "font");

        var machine = new FakeMachine(HostOs.Windows)
        {
            InstalledFonts = ["Segoe UI", "Segoe UI Emoji"],
            FontFileList =
            [
                new FontFile("Segoe UI", segoe, "Segoe UI (TrueType)"),
                new FontFile("Segoe UI", emoji, "Segoe UI Emoji (TrueType)"),
                new FontFile("Segoe UI", brand, "Segoe UI Brand (TrueType)"),
            ],
        };
        var warnings = new List<string>();
        var fonts = Isolated.Fonts(["Segoe UI"], machine, windowsFonts, warnings);

        Assert.Equal([new SandboxFont(brand, "Segoe UI Brand (TrueType)")], fonts);
        Assert.Empty(warnings);

        // Only Windows' own files: nothing staged, nothing said — the Sandbox has them.
        var systemOnly = new FakeMachine(HostOs.Windows) { InstalledFonts = ["Segoe UI"], FontFileList = [new FontFile("Segoe UI", segoe, "Segoe UI (TrueType)")] };
        Assert.Empty(Isolated.Fonts(["Segoe UI"], systemOnly, windowsFonts, warnings));
        Assert.Empty(warnings);

        var script = SandboxBootstrap.Script(Request() with { Fonts = fonts });

        Assert.Contains("if ([IO.File]::Exists($target)) {", script, StringComparison.Ordinal);
        Assert.Contains("Say \"the font $file is already there\"", script, StringComparison.Ordinal);
        Assert.Contains("catch { Say \"warning: the font $file could not be installed: $_\" }", script, StringComparison.Ordinal);
        Assert.DoesNotContain("Require-Administrator 'installing the fonts", script, StringComparison.Ordinal);
        Assert.Contains("Say 'warning: not an administrator, so the fonts are installed for the Sandbox user only'", script, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: font files have names such as Inter[opsz,wght].ttf, and a PowerShell path reads [ ] as a
    /// wildcard pattern — Copy-Item and Split-Path would miss the file or copy the wrong one. The
    /// bootstrap handles a font's file only through .NET's own calls, which take a path as written.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_font_file_with_brackets_in_its_name_is_handled_literally()
    {
        var variable = Path.Combine(root, "Inter[opsz,wght].ttf");
        File.WriteAllText(variable, "font");

        var request = Request() with { Fonts = [new SandboxFont(variable, "Inter Variable (TrueType)")] };
        var staging = Path.Combine(root, "cache", SandboxStaging.FolderName);
        SandboxStaging.Prepare(staging, request, SandboxPlan.Configuration(request));

        Assert.True(File.Exists(Path.Combine(staging, SandboxStaging.Fonts, "Inter[opsz,wght].ttf")));

        var script = SandboxBootstrap.Script(request);
        var install = script[script.IndexOf("function Install-Font", StringComparison.Ordinal)..script.IndexOf("function Announce-Fonts", StringComparison.Ordinal)];

        Assert.Contains(@"Install-Font 'C:\Cueline\cache\sandbox\fonts\Inter[opsz,wght].ttf' 'Inter Variable (TrueType)'", script, StringComparison.Ordinal);
        Assert.Contains("$file = [IO.Path]::GetFileName($path)", install, StringComparison.Ordinal);
        Assert.Contains("[IO.File]::Copy($path, $target, $false)", install, StringComparison.Ordinal);
        Assert.Contains("New-ItemProperty -LiteralPath $key", install, StringComparison.Ordinal);
        Assert.DoesNotContain("Copy-Item", install, StringComparison.Ordinal);
        Assert.DoesNotContain("Split-Path", install, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: PowerShell reads the typographic quotes ‘ ’ ‚ ‛ as single quotes too. A "sandbox.env" value
    /// or a font name with a ’ in it (Children’s Books) would end the literal and run the rest as
    /// code. Each is doubled like the plain one, so the value stays exactly the value.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Typographic_quotes_are_doubled_so_a_value_cannot_end_its_literal()
    {
        Assert.Equal("'Children’’s Books'", SandboxBootstrap.Quote("Children’s Books"));
        Assert.Equal("'a‘‘b‚‚c‛‛d''e'", SandboxBootstrap.Quote("a‘b‚c‛d'e"));

        var script = SandboxBootstrap.Script(Request(new SandboxEntry { Env = new() { ["SHOP"] = "x’; Remove-Item C:\\ -Recurse; ’" } }));

        Assert.Contains("    Set-MachineVariable 'SHOP' 'x’’; Remove-Item C:\\ -Recurse; ’’'", script, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: "sandbox.env" is set for the whole machine. A variable Cueline sets inside the Sandbox
    /// (DOTNET_ROOT, PLAYWRIGHT_BROWSERS_PATH, any CUELINE_ one) or Windows needs to run anything
    /// (PATH, ComSpec, SystemRoot, windir, PSModulePath) would be replaced, and the run would break in
    /// ways that point nowhere near the setting. Each is refused on the host, by name, in any case.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Sandbox_env_may_not_set_what_cueline_or_windows_sets()
    {
        foreach (var name in new[] { "dotnet_root", "CUELINE_SANDBOX", "cueline_record", "PLAYWRIGHT_BROWSERS_PATH", "Path", "COMSPEC", "SystemRoot", "WINDIR", "psmodulepath" })
        {
            var refused = Assert.Throws<RenderException>(() => Isolated.MachineVariables(new Dictionary<string, string> { [name] = "x" }));

            Assert.Contains(name, refused.Message, StringComparison.Ordinal);
        }

        Isolated.MachineVariables(new Dictionary<string, string> { ["MYSTUDIO_DATA"] = "x", ["CUELINEX"] = "y" });
    }

    /// <summary>
    /// Why: a desktop project's tests start their application from a build folder in the developer's
    /// profile (C:\Users\<you>\source\...) by an absolute path. Mapped to the same path inside, it
    /// works unchanged; only C:\Users itself and the Sandbox's own profiles are off limits.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_folder_in_the_developers_profile_keeps_its_path_inside()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), @"The Sandbox and its C:\Users paths are Windows only.");

        var paths = ProjectPaths.Defaults(root);
        var data = Folder("release");

        var mapped = Assert.Single(SandboxPlan.SharedFolders(paths, [new SandboxFolderEntry { Host = data }]));

        Assert.StartsWith(@"C:\Users\", mapped.SandboxFolder, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(Path.TrimEndingDirectorySeparator(data), mapped.SandboxFolder, ignoreCase: true);
    }

    /// <summary>
    /// Why: a folder mapped over C:\Users (where the Sandbox's own user, WDAGUtilityAccount, has its
    /// desktop and profile) or over C:\Program Files, C:\Program Files (x86) or C:\ProgramData itself
    /// hides what Windows keeps there, and two folders one inside the other leave it to chance which
    /// one the Sandbox shows. A folder below Program Files — a vendor's filters, say — stays allowed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_projects_folders_may_not_cover_the_users_or_the_program_roots_or_each_other()
    {
        var paths = ProjectPaths.Defaults(root);
        var data = Folder("data");
        var other = Folder("other");

        string Refused(params SandboxFolderEntry[] entries)
            => Assert.Throws<RenderException>(() => SandboxPlan.SharedFolders(paths, entries)).Message;

        Assert.Contains("user folders", Refused(new SandboxFolderEntry { Host = data, Sandbox = @"C:\Users" }), StringComparison.Ordinal);
        Assert.Contains("user folders", Refused(new SandboxFolderEntry { Host = data, Sandbox = @"C:\Users\WDAGUtilityAccount\Desktop\Data" }), StringComparison.Ordinal);

        foreach (var programRoot in new[] { @"C:\Program Files", @"c:\program files (x86)\", @"C:\ProgramData" })
            Assert.Contains("Map a folder below it", Refused(new SandboxFolderEntry { Host = data, Sandbox = programRoot }), StringComparison.Ordinal);

        Assert.Contains(
            "one inside the other",
            Refused(new SandboxFolderEntry { Host = data, Sandbox = @"C:\Data" }, new SandboxFolderEntry { Host = other, Sandbox = @"C:\Data\Source" }),
            StringComparison.Ordinal);
        Assert.Contains(
            "one inside the other",
            Refused(new SandboxFolderEntry { Host = data, Sandbox = @"C:\Data\Source" }, new SandboxFolderEntry { Host = other, Sandbox = @"C:\Data" }),
            StringComparison.Ordinal);

        var allowed = SandboxPlan.SharedFolders(paths,
        [
            new SandboxFolderEntry { Host = data, Sandbox = @"C:\Program Files\Watchtower\DirectShowFilters\LEAD" },
            new SandboxFolderEntry { Host = other, Sandbox = @"C:\ProgramData\Vendor" },
        ]);

        Assert.Equal(2, allowed.Count);
        Assert.Single(SandboxPlan.SharedFolders(paths, [new SandboxFolderEntry { Host = data, Sandbox = @"C:\UsersData" }]));
    }

    private string Folder(string name) => Directory.CreateDirectory(Path.Combine(root, name)).FullName;

    private SandboxRequest Request(SandboxEntry? settings = null)
    {
        var project = Path.Combine(root, "project");

        return new SandboxRequest(
            ProjectPaths.Defaults(project),
            null,
            Path.Combine(project, "bin", "Debug", "net10.0", "Stories.dll"),
            "checkout",
            [],
            new SandboxTools(null, null, null),
            [],
            settings ?? new SandboxEntry(),
            null,
            ViaLogon: false);
    }
}
