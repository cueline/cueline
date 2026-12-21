# Cueline.Selenium

Cueline stories on **Selenium WebDriver** — the official `Selenium.WebDriver` package — with the same
cursor, light, clapperboard, narration and film as on Playwright, through the same `ICamera`.
`Cueline.Selenium.XUnit` is the xUnit v3 adapter (`SeleniumStoryTest`), the counterpart of `Cueline.Playwright.XUnit`;
`Cueline.Selenium.NUnit` and `Cueline.Selenium.MSTest` are the NUnit and MSTest ones.
Built on `Cueline`, so a Selenium project never pulls Playwright in.

```csharp
public sealed class FindingAProduct : SeleniumStoryTest
{
    private ShopPage Shop => new(Stage);

    protected override SeleniumOptions Options => new() { Url = "https://shop.example.com" };

    protected override IEnumerable<Step> Story() =>
    [
        Step.Do(() => Shop.SearchForAsync("Blue mug"))
            .Cue("en", "We type Blue mug into the search box."),

        // A line of plain Selenium, put on camera where it stands.
        Step.Do(() => By.TagName("h1").OnCamera(Camera).PointAtAsync())
            .Cue("en", "The title tells you at once that this is the product you were looking for."),
    ];
}

public sealed class ShopPage(ISeleniumStage stage) : SeleniumPageObject(stage)
{
    public By SearchForm => By.CssSelector("form.search");

    public By SearchBox => By.Id("search");

    public Task SearchForAsync(string text) => TypeAsync(SearchBox, text);
}
```

`cueline render bin/Debug/net10.0/MyTests.dll finding-a-product` makes the film, exactly as for
a Playwright story.

## Three ways to put an action on camera

The same three as on Playwright, all running the same camera:

- **inherit** `SeleniumPageObject` and call `ClickAsync(By)`, `TypeAsync(By, text)`, `PointAtAsync(By)`;
- **compose**: a page object with a base class of its own takes an `ICamera` and calls
  `camera.ClickAsync(By.CssSelector("button.save"))`;
- **in place**: `driver.FindElement(By.Name("q")).OnCamera(Camera).TypeAsync("Ada")`, or
  `By.Name("q").OnCamera(Camera)`.

Prefer `By` to `IWebElement` in a page object: a `By` is looked up when the action runs, on whatever
page the browser is on by then, like a Playwright locator; an `IWebElement` belongs to the page it was
found on and goes stale after a navigation.

## The browser and its driver

Left alone, Cueline starts **Chrome**, headless, at the size of `capture` in `cueline.json`.
**Selenium Manager**, inside `Selenium.WebDriver`, finds Chrome and downloads the matching ChromeDriver
on first use (into `~/.cache/selenium`) — nothing to install by hand. On a GitHub Actions Ubuntu runner
Chrome is already there.

Another browser, a remote Grid, a profile or a proxy: hand `SeleniumOptions.Driver` a function that
starts it. It is called once per take, because a new take is a fresh browser:

```csharp
protected override SeleniumOptions Options => new()
{
    Driver = options => new EdgeDriver(new EdgeOptions { /* ... */ }),
};
```

## How a film is recorded, and why that way

From the browser's **own frames** — the DevTools screencast, the same source Playwright records Chromium
from — piped into ffmpeg at 25 frames a second. It works headless, on a build machine with no display,
and it never films the desktop: no notification, no other window and no real mouse pointer can get into
the picture. The alternative, filming the screen, needs a visible window on a desktop nobody touches,
which is exactly what a shared machine or a CI runner cannot promise.

The price: **recording needs a Chromium browser** (Chrome or Edge), because WebDriver itself has no way to
stream a page. A plain test run works in any browser; asking to film another one says so plainly.

While recording, Cueline registers its scripts in every document the page loads (as Playwright's init
scripts do), sizes the page — not the window — to the picture exactly, and keeps one invisible pixel in
the bottom-right corner changing, because headless Chrome sends no frame for a page that changes only on
the compositor (a travelling cursor). Recording needs **ffmpeg** on the PATH (`SeleniumOptions.Ffmpeg`
names another).

## What is the same

Everything: the cursor, the light (`look.highlight`, `look.scroll`, `look.click`), the clapperboard, the
timeline file, measuring runs, takes (`NewTakeAsync`), close-ups, frames-only runs (`--frames-only`),
covering data, insets photographed from an element, episodes, the report of a failed step, the story
reader, the narration and the cut. The scripts that draw and cover are the Playwright package's own
files, linked into this assembly — never copied.

```csharp
Step.Still()
    .Cue("en", "Every search starts with a question, and the question goes here, in the search box.")
    .Inset(InsetSource.Element(() => Shop.SearchForm, highlight: () => Shop.SearchBox), InsetPosition.BottomRight)
    .Redact(Redaction.Selector("#account")),

Step.Do(() => Profile.OpenAsync())
    .Cue("en", "Your profile shows the address we write to.")
    .Redact(() => Profile.Email),          // a By, found again while the story plays
```

- **Covering** (`.Redact(() => by)`, `Redaction.Selector`, `Redaction.Text`, `Redaction.Rectangle`,
  `look.redact`) lays the cover in the page, as on Playwright: the film, the guide's stills, every inset
  and `failure.png` show the cover, and `redactions.json` counts the places for the render report;
  `cueline scan` reads the finished film for what was left uncovered, whichever driver made it. On Chromium the covers go into every document before the page's own scripts, so a
  selector or a pattern is covered in the frame the page first paints it; on another browser (a plain
  test run or a frames-only run) they are put back every 40 ms and before every picture. An element
  named by a `By` is found again every 40 ms, at the start of every step and before every picture.
  If the application opens `alert` or `confirm` and the story has a `SeleniumOptions.Driver` of its own,
  give that driver `UnhandledPromptBehavior = UnhandledPromptBehavior.Ignore`, as Cueline's own Chrome has
  it: WebDriver otherwise dismisses the dialog at the next visit, before the story can answer it.
- **Insets** — `InsetSource.Element(() => by)`, and a region with one element inside it boxed — are the
  picture Playwright takes: a clip of the page round the element through the DevTools protocol, the box
  drawn when the film is cut. On a browser without DevTools it is WebDriver's picture of the element
  itself, with no room round it. A whole page as an inset (`InsetSource.Screen`) is Playwright's only.
- **Episodes**: `Episode<TStory>()` in `SeleniumStoryTest` plays another Selenium story on this story's
  browser, as `PlaywrightStoryTest` does; `IsEpisode` tells a story it is one.
- **A failed step** on a run `cueline` asked for leaves `failure.json` and `failure.png`, in the
  Playwright format; the `locator` is the `By` as Selenium writes it (`By.CssSelector: #search`), so
  `cueline` and the MCP server's tools read a Selenium failure like any other.
