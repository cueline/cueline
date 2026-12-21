using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>One run of one story in a Playwright browser. See <see cref="StoryRun{TOptions, TStage}"/>.</summary>
public sealed class PlaywrightRun : StoryRun<PlaywrightOptions, IPlaywrightStage>
{
    /// <summary>Prepares a run of one story. Nothing is opened yet.</summary>
    /// <param name="story">The class the story is read from. Its name decides what it publishes as.</param>
    /// <param name="options">
    /// How the run is set up, before the project's own settings are folded in. Can be left out and handed
    /// to <see cref="StoryRun{TOptions, TStage}.OpenAsync"/> instead, which is what a story whose settings
    /// depend on the run itself has to do — a per-language film asks the language before it names an address.
    /// </param>
    public PlaywrightRun(Type story, PlaywrightOptions? options = null)
        : base(story, options ?? new PlaywrightOptions(), stage => new PlaywrightUnderstudy(stage))
    {
    }

    /// <summary>The page, for the rare thing no page object covers.</summary>
    public IPage Page => ((PlaywrightSession)Open).Page;

    internal override string Opens => "browser";

    private protected override string NotOpen =>
        "There is no browser yet. This is reached before the fixture was set up, which usually "
        + "means a page object was touched outside an action lambda — and that same code would "
        + "fail while the story was being read, before any browser exists.";

    private protected override async Task<IStorySession<IPlaywrightStage>> StartAsync(PlaywrightOptions asked, CancellationToken cancellationToken)
        => await PlaywrightSession.StartAsync(
            Core.Resolve(asked, browser: true) with
            {
                Url = asked.Url ?? Core.Project.Url,
                Scroll = asked.Scroll ?? Scrolls.Parse(Core.Project.Look.Scroll),
            },
            cancellationToken);
}
