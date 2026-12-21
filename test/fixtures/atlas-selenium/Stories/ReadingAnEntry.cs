using Atlas.Selenium.Example.Pages;

using Cueline;
using Cueline.Selenium;
using Cueline.Selenium.XUnit;

namespace Atlas.Selenium.Example.Stories;

/// <summary>
/// The Playwright example's <c>ReadingAnEntry</c>, written on Selenium WebDriver: the same steps and the
/// same words, so the same <c>steps.json</c>, byte for byte.
/// </summary>
[CuelineStory(Order = 1, PerLanguage = true)]
[CuelineTitle("en", "Reading an entry")]
[CuelineTitle("pl", "Jak czytać hasło")]
[CuelineSetting("look.click.size", "70")]
public sealed class ReadingAnEntry : SeleniumStoryTest
{
    private AtlasPage Atlas => new(Stage);

    private string Harbour => Language == "pl" ? "Port" : "Harbour";

    private string OtherLanguage => Language == "pl" ? "English" : "Polski";

    protected override SeleniumOptions Options => new()
    {
        Url = AtlasPage.Address(Language, "index.html"),
    };

    protected override IEnumerable<Step> Story() =>
    [
        Step.Clip("intro.html", length: TimeSpan.FromSeconds(5))
            .Chapter("en", "Reading an entry")
            .Chapter("pl", "Jak czytać hasło")
            .Cue("en", "New to the Atlas of Elsewhere? In one minute you will find any entry, see its pictures and read it in your language.")
            .Cue("pl", "Pierwszy raz w Atlasie Gdzieindziej? W minutę nauczysz się znaleźć dowolne hasło, obejrzeć jego rysunki i przeczytać je w swoim języku."),

        Step.Agenda()
            .Cue("en", "Four short steps, and you are ready to read.")
            .Cue("pl", "Cztery krótkie kroki i możesz zacząć czytać."),

        Step.Still()
            .Chapter("en", "Find an entry")
            .Chapter("pl", "Znajdź hasło")
            .Cue("en", "Every entry starts with a question, and in the atlas the question goes here, in the search box.")
            .Cue("pl", "Każde hasło zaczyna się od pytania, a w atlasie pytanie wpisujemy właśnie tutaj, w pole wyszukiwania.")
            .Inset(InsetSource.Element(() => Atlas.SearchForm, highlight: () => Atlas.SearchBox), InsetPosition.BottomRight)
            .Redact(Redaction.Selector("#account")),

        Step.Do(() => Atlas.LookUpAsync("Lumenport"))
            .Cue("en", "We type Lumenport, press Enter, and the atlas lists what it found.")
            .Cue("pl", "Wpisujemy Lumenport, naciskamy Enter i atlas pokazuje, co znalazł."),

        Step.Do(() => Atlas.OpenResultAsync("Lumenport"))
            .Cue("en", "One click on the result opens the entry.")
            .Cue("pl", "Jedno kliknięcie w wynik otwiera hasło."),

        Step.Do(() => Atlas.PointAtTitleAsync())
            .Chapter("en", "The entry at a glance")
            .Chapter("pl", "Hasło w skrócie")
            .CloseUp()
            .Hold(TimeSpan.FromMilliseconds(1500))
            .Cue("en", "The title tells you at once that this is the entry you were looking for.")
            .Cue("pl", "Tytuł od razu mówi, że to właśnie hasło, którego szukasz."),

        Step.Do(() => Atlas.OpenPictureAsync())
            .Hold(TimeSpan.FromMilliseconds(2000))
            .Cue("en", "Click a picture to see it full size, with its description and its author.")
            .Cue("pl", "Kliknij rysunek, a zobaczysz go w pełnym rozmiarze, razem z opisem i autorem."),

        Step.OffCamera(() => Atlas.ClosePictureAsync()),

        Step.Do(() => Atlas.OpenSectionAsync(Harbour))
            .Chapter("en", "Go to a section")
            .Chapter("pl", "Przejdź do sekcji")
            .Hold(TimeSpan.FromMilliseconds(3500))
            .Cue("en", "A long entry? The table of contents takes you straight to the part you need, here: the harbour.")
            .Cue("pl", "Długie hasło? Spis treści zaprowadzi Cię prosto do potrzebnej części, tutaj do portu."),

        Step.Do(() => Atlas.PointAtLanguagesAsync())
            .Chapter("en", "In your language")
            .Chapter("pl", "W Twoim języku")
            .Cue("en", "Prefer another language? The language switch opens the same entry in it.")
            .Cue("pl", "Wolisz inny język? Przełącznik języków otworzy to samo hasło w wybranym języku."),

        Step.Do(() => Atlas.SwitchLanguageAsync(OtherLanguage))
            .Hold(TimeSpan.FromMilliseconds(1500))
            .Cue("en", "That is all it takes. Happy reading!")
            .Cue("pl", "To wszystko. Miłej lektury!"),
    ];
}
