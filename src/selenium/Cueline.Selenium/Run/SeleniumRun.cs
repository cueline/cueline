using OpenQA.Selenium;

namespace Cueline.Selenium;

/// <summary>One run of one story in a browser Selenium drives. See <see cref="StoryRun{TOptions, TStage}"/>.</summary>
public sealed class SeleniumRun : StoryRun<SeleniumOptions, ISeleniumStage>
{
    /// <summary>Prepares a run of one story. Nothing is opened yet.</summary>
    /// <param name="story">The class the story is read from. Its name decides what it publishes as.</param>
    /// <param name="options">How the run is set up; may be handed to <see cref="StoryRun{TOptions, TStage}.OpenAsync"/> instead.</param>
    public SeleniumRun(Type story, SeleniumOptions? options = null)
        : base(story, options ?? new SeleniumOptions(), stage => new SeleniumUnderstudy(stage))
    {
    }

    /// <summary>The driver, for the rare thing no page object covers.</summary>
    public IWebDriver Driver => ((SeleniumSession)Open).Driver;

    internal override string Opens => "browser";

    private protected override string NotOpen =>
        "There is no browser yet. This is reached before the fixture was set up, which usually means a page " +
        "object touched the driver outside an action lambda — and that same code would fail while the story " +
        "was being read, before any browser exists.";

    private protected override async Task<IStorySession<ISeleniumStage>> StartAsync(SeleniumOptions asked, CancellationToken cancellationToken)
        => await SeleniumSession.StartAsync(
            Core.Resolve(asked, browser: true) with
            {
                Url = asked.Url ?? Core.Project.Url,
                Scroll = asked.Scroll ?? Scrolls.Parse(Core.Project.Look.Scroll),
            },
            cancellationToken);
}
