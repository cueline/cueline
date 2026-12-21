using Atlas.Example.Pages;

using Cueline;
using Cueline.Playwright;
using Cueline.Playwright.XUnit;

namespace Atlas.Example.Stories;

/// <summary>
/// A film of two takes: a reader looks up one entry, then opens a fresh browser and looks up another.
/// <para>
/// A new take is a new browser context, with new storage and its own recording; the film joins the two
/// as one. The step that opens it is <c>Step.OffCamera</c>, because the seam between two video files is
/// not something a viewer should watch. Each take opens on the start page again, so the second look-up
/// is written out like the first.
/// </para>
/// </summary>
[CuelineStory(Order = 2, PerLanguage = true)]
public sealed class ReadingTwoEntries : PlaywrightStoryTest
{
    private AtlasPage Atlas => new(Stage);

    private string Second => Language == "pl" ? "Dolina Ashby" : "Ashby Vale";

    protected override PlaywrightOptions Options => new()
    {
        Url = AtlasPage.Address(Language, "index.html"),
    };

    protected override IEnumerable<Step> Story() =>
    [
        Step.Do(() => Atlas.OpenEntryAsync("Lumenport"))
            .Chapter("en", "Reading two entries")
            .Chapter("pl", "Jak czytać dwa hasła")
            .Cue("en", "Two entries, one after the other. We start with Lumenport.")
            .Cue("pl", "Dwa hasła, jedno po drugim. Zaczynamy od Lumenportu."),

        Step.Do(() => Atlas.PointAtTitleAsync())
            .CloseUp()
            .Hold(TimeSpan.FromMilliseconds(1500))
            .Cue("en", "The title confirms that this is the right entry.")
            .Cue("pl", "Tytuł potwierdza, że to właściwe hasło."),

        // A fresh browser: new storage and a new recording, cut out of the film.
        Step.OffCamera(() => NewTakeAsync()),

        Step.Still()
            .Chapter("en", "The second entry")
            .Chapter("pl", "Drugie hasło")
            .Cue("en", "A new take is a fresh browser, so nothing is left from the first one, and we begin at the start page again.")
            .Cue("pl", "Nowe ujęcie to świeża przeglądarka, więc nic nie zostało z pierwszego i znów zaczynamy od strony startowej."),

        Step.Do(() => Atlas.OpenEntryAsync(Second))
            .Cue("en", "This time we look up Ashby Vale.")
            .Cue("pl", "Tym razem wyszukujemy Dolinę Ashby."),

        // A line of plain Playwright put on camera where it stands, with no page object at all:
        // OnCamera brings the heading into view, travels the cursor there and lights it, exactly as
        // a page object's PointAtAsync would.
        Step.Do(() => Page.Locator("#title").OnCamera(Camera).PointAtAsync())
            .CloseUp()
            .Hold(TimeSpan.FromMilliseconds(1500))
            .Cue("en", "Two takes, one film.")
            .Cue("pl", "Dwa ujęcia, jeden film."),
    ];
}
