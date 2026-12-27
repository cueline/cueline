using System.ComponentModel;

namespace Cueline.Tests;

/// <summary>
/// Which file a bare program name means on Windows. A project's folder is often the current one, so a
/// program planted there must never be run in place of the real one.
/// </summary>
[Collection(ConsoleCollection.Name)]
public sealed class ProgramStartResolutionTests : IDisposable
{
    private readonly TempFolder _temp = new TempFolder().Created();

    public void Dispose() => _temp.Dispose();

    /// <summary>
    /// Why: a file planted in the project's folder would run instead of the real program.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_program_planted_in_the_current_folder_is_not_chosen()
    {
        WindowsOnly();
        var planted = _temp.Folder("project");

        foreach (var name in new[] { "ffmpeg.exe", "node.cmd", "cmd.exe", "powershell.exe", "cueline-planted-5c1e.exe" })
            File.WriteAllText(Path.Combine(planted, name), string.Empty);

        using var console = new ConsoleCapture(planted);

        foreach (var name in new[] { "ffmpeg", "node", "cmd", "powershell" })
        {
            var found = ProgramStart.Locate(name);

            // Not found at all is as good as found elsewhere: a machine without ffmpeg has none to find.
            Assert.False(found is not null && found.StartsWith(planted, StringComparison.OrdinalIgnoreCase), found);
        }

        Assert.Null(ProgramStart.Locate("cueline-planted-5c1e"));
    }

    /// <summary>
    /// Why: a relative PATH entry means a folder under the current one, where anything may be planted.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Relative_path_entries_are_skipped()
    {
        WindowsOnly();
        var folder = _temp.Folder("tools");
        File.WriteAllText(Path.Combine(folder, "tool.exe"), string.Empty);

        using var console = new ConsoleCapture(folder);

        Assert.Null(ProgramStart.Find("tool", ".;..\\tools;;\\", ".EXE"));
        Assert.Null(ProgramStart.Find("tool", null, null));
    }

    /// <summary>
    /// Why: a script earlier on the PATH would run instead of the program.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void An_exe_anywhere_on_the_path_wins_over_a_script_found_with_PATHEXT()
    {
        WindowsOnly();
        var scripts = _temp.Folder("scripts");
        var programs = _temp.Folder("program files");
        File.WriteAllText(Path.Combine(scripts, "tool.cmd"), string.Empty);
        var path = $"{scripts};\"{programs}\"";

        Assert.Equal(Path.Combine(scripts, "tool.cmd"), ProgramStart.Find("tool", path, ".COM;.EXE;.BAT;.CMD"));
        Assert.Null(ProgramStart.Find("tool", path, ".EXE"));

        File.WriteAllText(Path.Combine(programs, "tool.exe"), string.Empty);

        Assert.Equal(Path.Combine(programs, "tool.exe"), ProgramStart.Find("tool", path, ".COM;.EXE;.BAT;.CMD"));
        Assert.Equal(Path.Combine(scripts, "tool.cmd"), ProgramStart.Find("tool.cmd", path, ".COM;.EXE;.BAT;.CMD"));
    }

    /// <summary>
    /// Why: a shell of the same name elsewhere would run instead of Windows' own.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("cmd", "cmd.exe")]
    [InlineData("powershell.exe", "WindowsPowerShell\\v1.0\\powershell.exe")]
    public void Windows_shells_come_from_System32(string program, string expected)
    {
        WindowsOnly();

        Assert.Equal(Path.Combine(Environment.SystemDirectory, expected), ProgramStart.Locate(program));
    }

    /// <summary>
    /// Why: another dotnet on the PATH would run instead of the one running Cueline.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Dotnet_is_the_host_running_this_process_when_that_is_dotnet()
    {
        WindowsOnly();
        var found = ProgramStart.Locate("dotnet");

        if (Path.GetFileName(Environment.ProcessPath!).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
            Assert.Equal(Environment.ProcessPath, found);
        else
            Assert.Equal("dotnet.exe", Path.GetFileName(found), ignoreCase: true);
    }

    /// <summary>
    /// Why: a missing program would be left to Windows, which looks in the current folder.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_program_that_is_not_found_is_reported_as_not_installed()
    {
        WindowsOnly();
        const string Missing = "cueline-no-such-program-91bd";

        var missing = Assert.Throws<Win32Exception>(() => ProgramStart.Resolve(ProgramStart.For(Missing, [])));
        var said = Assert.Throws<CuelineException>(() => ProgramStart.Start(ProgramStart.For(Missing, [])));

        Assert.True(ProgramStart.IsMissing(missing));
        Assert.StartsWith($"'{Missing}' could not be started: ", said.Message, StringComparison.Ordinal);
    }

    private static void WindowsOnly()
        => Assert.SkipUnless(OperatingSystem.IsWindows(), "Cueline finds programs itself only on Windows.");
}
