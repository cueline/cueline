using Cueline;
using Cueline.Playwright;
using Cueline.Playwright.XUnit;

using McpFixture.Pages;

namespace McpFixture.Stories;

/// <summary>A story that plays.</summary>
public sealed class WritingANote : PlaywrightStoryTest
{
    private NotesPage Notes => new(Stage);

    protected override PlaywrightOptions Options => new() { Url = NotesPage.Address };

    protected override IEnumerable<Step> Story() =>
    [
        Step.Still()
            .Chapter("en", "Writing a note")
            .Cue("en", "This is where your notes live."),

        Step.Do(() => Notes.TitleAsync("Groceries"))
            .Cue("en", "Type a title."),

        Step.Do(() => Notes.SaveAsync())
            .Cue("en", "Click Save."),
    ];
}
