using Cueline.Cli;
using Cueline.Render.Scan;

namespace Cueline.Tests;

/// <summary>
/// The user's own folders stay off the screen the tool prints to, and the scan finds them in a film
/// that shows them anyway. The account names here are made up.
/// </summary>
public sealed class ProfilePathsTests
{
    private static readonly IReadOnlyList<(string Folder, string Shown)> Folders = ProfilePaths.Folders(
        name => name switch
        {
            // A tutorial's own home folder, as a recording sets it...
            "USERPROFILE" => @"C:\Tutorial\home",
            _ => null,
        },
        // ...while Windows still hands out the real one.
        folder => folder switch
        {
            Environment.SpecialFolder.LocalApplicationData => @"C:\Users\anna\AppData\Local",
            Environment.SpecialFolder.ApplicationData => @"C:\Users\anna\AppData\Roaming",
            Environment.SpecialFolder.UserProfile => @"C:\Users\anna",
            _ => string.Empty,
        });

    /// <summary>
    /// Why: <c>cueline doctor</c> printed <c>C:\Users\&lt;name&gt;\AppData\Local\Microsoft\WindowsApps\wsb.exe</c>
    /// in a published film, though the recording had moved the profile to a folder of its own: the
    /// real profile has to be hidden as well as the one the environment names.
    /// </summary>
    [Fact]
    public void Shows_the_real_and_the_moved_profile_through_their_variables()
    {
        Assert.Equal(
            @"wsb              %LOCALAPPDATA%\Microsoft\WindowsApps\wsb.exe - command line",
            ProfilePaths.Hide(@"wsb              C:\Users\anna\AppData\Local\Microsoft\WindowsApps\wsb.exe - command line", Folders));
        Assert.Equal(@"%USERPROFILE%\.nuget\packages", ProfilePaths.Hide(@"c:\users\ANNA\.nuget\packages", Folders));
        Assert.Equal(@"It lands in %USERPROFILE%\piper\voices", ProfilePaths.Hide(@"It lands in C:\Tutorial\home\piper\voices", Folders));
        Assert.Equal(@"""%APPDATA%""", ProfilePaths.Hide(@"""C:\Users\anna\AppData\Roaming""", Folders));
    }

    /// <summary>Why: only a whole folder is someone's profile; a longer name beside it is someone else's.</summary>
    [Fact]
    public void Leaves_folders_that_only_begin_like_the_profile()
    {
        Assert.Equal(@"C:\Users\annabel\film.mp4", ProfilePaths.Hide(@"C:\Users\annabel\film.mp4", Folders));
        Assert.Equal(@"C:\Tutorial\homework", ProfilePaths.Hide(@"C:\Tutorial\homework", Folders));
    }

    /// <summary>
    /// Why: the tool writes in pieces — a prompt without a line break, a path written in two halves —
    /// and the screen must neither wait for a prompt's answer nor see a path cut in two.
    /// </summary>
    [Fact]
    public void The_writer_hides_a_path_written_in_pieces_and_passes_a_prompt_at_once()
    {
        var screen = new StringWriter();
        using var writer = new ProfilePaths.HidingWriter(screen, Folders);

        writer.Write("Choose [piper]: ");
        Assert.Equal("Choose [piper]: ", screen.ToString());

        writer.Write(@"found  C:\Us");
        writer.Write(@"ers\anna\AppData\Local\ffmpeg.exe");
        writer.WriteLine();

        Assert.Equal("Choose [piper]: found  %LOCALAPPDATA%\\ffmpeg.exe" + screen.NewLine, screen.ToString());
    }

    /// <summary>
    /// Why: the scan is the last look before a film is published — a path into someone's profile
    /// tells who recorded it, and a folder that only happens to be called "home" does not.
    /// </summary>
    [Fact]
    public void The_scan_finds_the_account_name_in_a_profile_path()
    {
        Assert.Contains(SecretDetectors.Find(@"wsb  C:\Users\anna\AppData\Local\wsb.exe"), m => m is { Kind: SecretDetectors.UserFolder, Value: "anna" });
        Assert.Contains(SecretDetectors.Find(@"C:|Users|anna|AppData"), m => m.Kind == SecretDetectors.UserFolder);
        // As Windows' OCR read the line off film 02 (2026-12-04): spaces around every separator.
        Assert.Contains(SecretDetectors.Find(@"C : \Users \anna \AppData \Loca1 \Mic rosoft\WindowsApps \wsb. exe"), m => m is { Kind: SecretDetectors.UserFolder, Value: "anna" });
        Assert.Contains(SecretDetectors.Find("cd /home/anna/projects"), m => m is { Kind: SecretDetectors.UserFolder, Value: "anna" });

        Assert.DoesNotContain(SecretDetectors.Find(@"It lands in C:\CuelineTutorial\home\piper\voices"), m => m.Kind == SecretDetectors.UserFolder);
        Assert.DoesNotContain(SecretDetectors.Find(@"C:\Users\Public\Documents"), m => m.Kind == SecretDetectors.UserFolder);
        Assert.DoesNotContain(SecretDetectors.Find(@"%LOCALAPPDATA%\Microsoft\WindowsApps\wsb.exe"), m => m.Kind == SecretDetectors.UserFolder);
        Assert.DoesNotContain(SecretDetectors.Find(@"C:\Users\%USERNAME%\.nuget"), m => m.Kind == SecretDetectors.UserFolder);
    }
}
