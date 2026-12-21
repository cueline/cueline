using Cueline;
using Cueline.Playwright;
using Cueline.Playwright.XUnit;
using McpFixture.Pages;

namespace McpFixture.Stories;

/// <summary>A story that fails on its third step: the page has no Publish button.</summary>
public sealed class PublishingANote : PlaywrightStoryTest
{
    private NotesPage Notes => new(Stage);

    protected override PlaywrightOptions Options => new() { Url = NotesPage.Address };

    protected override IEnumerable<Step> Story() =>
    [
        Step.Still()
            .Chapter("en", "Publishing a note")
            .Cue("en", "Notes can be published."),

        Step.Do(() => Notes.TitleAsync("Groceries"))
            .Cue("en", "Type a title."),

        Step.Do(() => Notes.PublishAsync())
            .Cue("en", "Click Publish."),
    ];
}
