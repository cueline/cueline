using System.Text.RegularExpressions;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

public sealed class InitWizardTests : IDisposable
{
    private readonly string root = Path.Combine(
        Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Why: init walks you through questions, like other tools do. Every
    /// question has a suggestion, so pressing Enter all the way down must give exactly the project
    /// 'cueline init' writes without asking — the wizard is a way to change the defaults, never a
    /// second set of them.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Enter_all_the_way_down_writes_the_same_project_as_no_questions()
    {
        var asked = Folder("asked", "my-tutorials");
        var plain = Folder("plain", "my-tutorials");
        var output = new StringWriter();

        var exit = Init.Start(asked, null, null, null, yes: false, Keyboard(output, string.Concat(Enumerable.Repeat("\n", 20))));

        Init.Run(plain);

        Assert.Equal(0, exit);
        Assert.Contains("Project name", output.ToString());

        foreach (var file in Directory.EnumerateFiles(plain, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(plain, file);

            var written = File.ReadAllText(Path.Combine(asked, relative));

            // The question's answer is written down where it can be seen and changed; --yes writes nothing.
            if (relative == "cueline.json")
            {
                Assert.Contains("\"markAiNarration\": true", written, StringComparison.Ordinal);
                written = Regex.Replace(written, @"[ \t]*// Whether a film says.*?""markAiNarration"": true,\r?\n\r?\n", string.Empty, RegexOptions.Singleline);
            }

            Assert.Equal(File.ReadAllText(file), written);
        }
    }

    /// <summary>
    /// Why: every answer the wizard takes has to reach cueline.json in the shape the rest of Cueline
    /// reads — the voices as "voices": { "pl": { "engine": "azure", "voice": ... } }, which the
    /// speech engines read, the click mark, the picture size, the films folder and the retention — and
    /// a desktop project has to get the desktop adapter of the framework chosen.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Writes_every_answer_into_the_configuration_and_the_project()
    {
        var folder = Folder("answers", "pet-hotel");
        var answers = string.Join('\n',
            "PetHotel.Films", // name
            "desktop",        // target
            "nunit",          // framework
            "",               // program: none yet
            "en, pl",         // languages
            "",               // en: piper
            "",               // en: suggested voice
            "azure",          // pl: azure
            "",               // pl: suggested voice
            "",               // AI mark: yes
            "outline",        // highlight
            "2",              // click: none
            "1920x1080",      // size
            "films",          // films folder
            "30",             // retention
            "y");             // write it

        var exit = Init.Start(folder, null, null, null, yes: false, Keyboard(new StringWriter(), answers));

        var config = ProjectConfig.Load(folder);
        var project = File.ReadAllText(Path.Combine(folder, "PetHotelFilms.csproj"));
        var story = File.ReadAllText(Path.Combine(folder, "Stories", "HowToGetStarted.cs"));

        Assert.Equal(0, exit);
        Assert.Equal(["en", "pl"], config.Languages);
        Assert.Equal(new VoiceEntry("piper", "en_US-ljspeech-high"), config.Voices["en"]);
        Assert.Equal(new VoiceEntry("azure", "pl-PL-AgnieszkaNeural"), config.Voices["pl"]);
        Assert.Equal("outline", config.Look.Highlight);
        Assert.Equal("none", config.Look.Click?.Mark);
        Assert.Equal((1920, 1080), (config.Capture.Width, config.Capture.Height));
        Assert.Equal("films", config.Paths.Films);
        Assert.Equal(30, config.Cache.RetentionDays);
        Assert.Contains("\"Cueline.Desktop.NUnit\"", project);
        Assert.Contains("<TargetFramework>net10.0-windows</TargetFramework>", project);
        Assert.Contains("[TestFixture]\npublic sealed class HowToGetStarted : DesktopStoryTest", story);
        Assert.Contains(".Cue(\"pl\", \"To jest aplikacja, o której jest ta historia.\"", story);
        Assert.True(File.Exists(Path.Combine(folder, "Pages", "MainWindow.cs")));
        Assert.DoesNotContain("__", story);
    }

    /// <summary>
    /// Why: a web project pointed at its own application must not carry steps written for another
    /// page — they would fail on the first film. The address goes into cueline.json as "url", where
    /// every story starts unless it says otherwise, and the story is a first look at that page.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void An_address_of_your_own_goes_into_the_configuration_and_drops_the_demo()
    {
        var folder = Folder("own", "shop");
        var answers = string.Join('\n', "", "web", "xunit", "https://shop.example.com/admin?tab=1&x=2", "", "", "", "", "", "", "", "", "", "", "y");

        Init.Start(folder, null, null, null, yes: false, Keyboard(new StringWriter(), answers));

        var story = File.ReadAllText(Path.Combine(folder, "Stories", "HowToGetStarted.cs"));

        Assert.Equal("https://shop.example.com/admin?tab=1&x=2", ProjectConfig.Load(folder).Url);
        Assert.DoesNotContain("SearchPage", story, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(folder, "Pages", "StartPage.cs")));
        Assert.False(File.Exists(Path.Combine(folder, "Pages", "SearchPage.cs")));
    }

    /// <summary>
    /// Why: a wrong answer must be asked again with a reason, not crash the command and not be taken
    /// as something nobody chose.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Asks_again_after_an_answer_it_cannot_use()
    {
        var folder = Folder("again", "retry");
        var output = new StringWriter();
        var answers = string.Join('\n', "", "desktop", "junit", "7", "nunit", "", "en", "", "", "", "", "", "", "huge", "1920x1080", "", "", "y");

        Init.Start(folder, null, null, null, yes: false, Keyboard(output, answers));

        var text = output.ToString();

        Assert.Contains("Type a number from 1 to 3, or one of: xunit, nunit, mstest.", text);
        Assert.Contains("Type it as width x height", text);
        Assert.Contains("\"Cueline.Desktop.NUnit\"", File.ReadAllText(Path.Combine(folder, "Retry.csproj")));
        Assert.Equal(1920, ProjectConfig.Load(folder).Capture.Width);
    }

    /// <summary>
    /// Why: the summary is the last chance to back out. "n" there must leave the folder exactly as it
    /// was, and say so.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Writes_nothing_when_the_answer_to_write_it_is_no()
    {
        var folder = Folder("no", "declined");
        var output = new StringWriter();
        var answers = string.Concat(Enumerable.Repeat("\n", 15)) + "n\n";

        var exit = Init.Start(folder, null, null, null, yes: false, Keyboard(output, answers));

        Assert.Equal(1, exit);
        Assert.Contains("About to write:", output.ToString());
        Assert.Contains("Nothing was written.", output.ToString());
        Assert.Empty(Directory.EnumerateFileSystemEntries(folder));
    }

    /// <summary>
    /// Why: CI runs 'cueline init folder' with no keyboard. A question there would hang the build or
    /// read whatever is in the pipe, so without a terminal — and with flags, or --yes — init must ask
    /// nothing and write what the flags say, exactly as before the wizard existed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(false, false, null)]
    [InlineData(true, true, null)]
    [InlineData(true, false, "nunit")]
    public void Asks_nothing_without_a_keyboard_or_with_flags_or_yes(bool interactive, bool yes, string? framework)
    {
        var folder = Folder($"quiet-{interactive}-{yes}-{framework}", "quiet");
        var output = new StringWriter();
        var terminal = new Terminal(new StringReader("desktop\nmstest\n"), output, interactive);

        var exit = Init.Start(folder, null, null, framework, yes, terminal);

        Assert.Equal(0, exit);
        Assert.DoesNotContain("Project name", output.ToString());
        Assert.Contains(framework is null ? "\"Cueline.Playwright.XUnit\"" : "\"Cueline.Playwright.NUnit\"", File.ReadAllText(Path.Combine(folder, "Quiet.csproj")));
    }

    /// <summary>
    /// Why: ten answers given for a folder that turns out to be full are ten answers wasted. The
    /// wizard refuses before its first question, like the flag-only init refuses before writing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Refuses_a_folder_with_a_project_before_the_first_question()
    {
        var folder = Folder("full", "full");
        var output = new StringWriter();

        File.WriteAllText(Path.Combine(folder, "README.md"), "mine");

        Assert.Throws<RenderException>(() => Init.Start(folder, null, null, null, yes: false, Keyboard(output, "\n")));
        Assert.DoesNotContain("Project name", output.ToString());
        Assert.Equal("mine", File.ReadAllText(Path.Combine(folder, "README.md")));
    }

    /// <summary>
    /// Why: ElevenLabs has no voice to suggest, so whoever types one has to be told where to find it first.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Says_where_to_find_an_elevenlabs_voice_before_asking_for_it()
    {
        var folder = Folder("eleven", "voiced");
        var output = new StringWriter();
        var answers = string.Join('\n', "", "web", "xunit", "", "", "elevenlabs", "my-voice-id")
            + string.Concat(Enumerable.Repeat("\n", 20));

        Init.Start(folder, null, null, null, yes: false, Keyboard(output, answers));

        var text = output.ToString();
        var note = text.IndexOf("Type the voice id of a voice in your ElevenLabs", StringComparison.Ordinal);
        var question = text.IndexOf("Voice for 'en' (elevenlabs)", StringComparison.Ordinal);

        Assert.InRange(note, 0, question - 1);
        Assert.Equal(new VoiceEntry("elevenlabs", "my-voice-id"), ProjectConfig.Load(folder).Voices["en"]);
    }

    /// <summary>
    /// Why: a suggested default voice of ElevenLabs stops working after 31 December 2026.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void No_elevenlabs_voice_is_suggested()
        => Assert.Empty(VoiceChoices.Suggest("elevenlabs", Language.Parse("en")));

    private static Terminal Keyboard(TextWriter output, string answers) => new(new StringReader(answers), output, interactive: true);

    private string Folder(string group, string name)
    {
        var folder = Path.Combine(root, group, name);

        Directory.CreateDirectory(folder);

        return folder;
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}
