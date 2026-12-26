using Cueline.Artifacts;
using Cueline.Cli;

namespace Cueline.Tests;

/// <summary>What <c>cueline init</c> refuses before anything is written, and what it lets through.</summary>
public sealed class InitOptionsTests
{
    [Fact]
    public void The_defaults_are_a_project_that_can_be_written()
    {
        var options = new InitOptions();

        Assert.Same(options, options.Checked());
    }

    [Fact]
    public void A_desktop_project_drives_no_browser()
    {
        var thrown = Assert.Throws<CuelineException>(() => new InitOptions { Target = FilmTarget.Desktop, Driver = BrowserDriver.Selenium }.Checked());

        Assert.StartsWith("--driver selenium is for web stories", thrown.Message, StringComparison.Ordinal);
        new InitOptions { Target = FilmTarget.Desktop, Driver = BrowserDriver.Playwright }.Checked();
        new InitOptions { Target = FilmTarget.Web, Driver = BrowserDriver.Selenium }.Checked();
    }

    [Theory]
    [InlineData("localhost:3000")]
    [InlineData("ftp://example.com")]
    [InlineData("file:///C:/site/index.html")]
    [InlineData("/relative/path")]
    [InlineData("not an address")]
    public void A_web_start_has_to_be_an_address_a_browser_can_open(string start)
    {
        var thrown = Assert.Throws<CuelineException>(() => new InitOptions { Start = start }.Checked());

        Assert.Equal($"'{start}' is not an address a browser can open. Give a full one, starting with https:// or http://.", thrown.Message);
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("http://localhost:3000/app")]
    [InlineData("  \"https://example.com\"  ")]
    [InlineData("'http://localhost:5000'")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_web_start_that_is_an_address_or_missing_passes(string? start)
        => new InitOptions { Start = start }.Checked();

    [Fact]
    public void A_desktop_start_is_a_program_and_is_not_held_to_an_address()
        => new InitOptions { Target = FilmTarget.Desktop, Start = @"C:\Program Files\App\app.exe" }.Checked();

    [Fact]
    public void A_project_needs_a_language()
    {
        var thrown = Assert.Throws<CuelineException>(() => new InitOptions { Languages = [] }.Checked());

        Assert.Equal("A project needs at least one language.", thrown.Message);
    }

    [Theory]
    [InlineData(63, 800)]
    [InlineData(7681, 800)]
    [InlineData(1280, 63)]
    [InlineData(1280, 4321)]
    [InlineData(0, 0)]
    public void A_picture_has_a_size_a_film_can_have(int width, int height)
    {
        var thrown = Assert.Throws<CuelineException>(() => new InitOptions { Width = width, Height = height }.Checked());

        Assert.Equal($"{width}x{height} is not a picture size a film can have. Try 1280x800 or 1920x1080.", thrown.Message);
    }

    [Theory]
    [InlineData(64, 64)]
    [InlineData(7680, 4320)]
    [InlineData(1920, 1080)]
    public void The_edges_of_a_picture_size_are_allowed(int width, int height)
        => new InitOptions { Width = width, Height = height }.Checked();

    [Fact]
    public void The_cache_cannot_keep_things_for_less_than_nothing()
    {
        var thrown = Assert.Throws<CuelineException>(() => new InitOptions { RetentionDays = -1 }.Checked());

        Assert.Equal("The cache cannot keep things for a negative number of days. 0 keeps everything.", thrown.Message);
        new InitOptions { RetentionDays = 0 }.Checked();
    }

    [Fact]
    public void Every_language_needs_a_voice()
    {
        var voices = new Dictionary<string, VoiceEntry>(StringComparer.Ordinal) { ["en"] = new("piper", "en_US-ljspeech-high") };

        var thrown = Assert.Throws<CuelineException>(() => new InitOptions { Languages = ["en", "pl"], Voices = voices }.Checked());

        Assert.Equal("Nobody reads 'pl': it has no voice.", thrown.Message);

        voices["pl"] = new("piper", "pl_PL-gosia-medium");
        new InitOptions { Languages = ["en", "pl"], Voices = voices }.Checked();
    }

    [Fact]
    public void Of_two_mistakes_the_one_checked_first_is_told()
    {
        var thrown = Assert.Throws<CuelineException>(
            () => new InitOptions { Languages = [], Width = 1, RetentionDays = -1 }.Checked());

        Assert.Equal("A project needs at least one language.", thrown.Message);

        thrown = Assert.Throws<CuelineException>(
            () => new InitOptions { RetentionDays = -1, Voices = new Dictionary<string, VoiceEntry>() }.Checked());

        Assert.StartsWith("The cache cannot keep things", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_click_mark_is_checked_the_way_the_project_file_checks_it()
    {
        Assert.Throws<CuelineException>(() => new InitOptions { Click = new ClickEntry { Mark = "sparkle" } }.Checked());
        new InitOptions { Click = new ClickEntry { Mark = "none" } }.Checked();
    }
}
