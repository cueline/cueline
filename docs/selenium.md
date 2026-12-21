# Selenium WebDriver

A suite on Selenium gets the same films. `Cueline.Selenium` is built on the official `Selenium.WebDriver`
package (and on `Cueline`, so no Playwright comes with it); `Cueline.Selenium.XUnit` is its xUnit v3
adapter, `SeleniumStoryTest`, and `Cueline.Selenium.NUnit` and `Cueline.Selenium.MSTest` are the same `SeleniumStoryTest`
for NUnit (with `[TestFixture]`) and MSTest (with `[TestClass]`). The cursor, the light, the clapperboard, the timeline and the cut are the same,
through the same `ICamera` — the scripts that draw are the Playwright package's own files, linked:

```csharp
public sealed class ReadingAnEntry : SeleniumStoryTest
{
    protected override SeleniumOptions Options => new() { Url = AtlasPage.Address(Language, "index.html") };

    protected override IEnumerable<Step> Story() =>
    [
        Step.Do(() => By.Id("q").OnCamera(Camera).TypeAsync("Lumenport"))
            .Cue("en", "We type Lumenport into the search box."),
    ];
}
```

`SeleniumPageObject` mirrors `PlaywrightPageObject` with `By` in place of locators, and a story does on Selenium
what it does on Playwright: covers data (`.Redact(() => by)`, `Redaction.Selector`, `Redaction.Text`,
`look.redact`), photographs an element for an inset (`InsetSource.Element(() => by)`), plays another
story as an episode (`Episode<TStory>()` in `SeleniumStoryTest`) and leaves `failure.json` when a step
fails. Selenium Manager downloads the
browser's driver by itself. A film is recorded from Chrome's (or Edge's) own frames — headless, never
from the screen — so recording needs a Chromium browser and ffmpeg; plain test runs work in any browser.
The Selenium Atlas story ([`test/fixtures/atlas-selenium`](../test/fixtures/atlas-selenium))
reads into the same `steps.json` as its Playwright twin, byte for byte (`test/conformance/Selenium.cs`). The details:
[src/selenium/Cueline.Selenium/README.md](../src/selenium/Cueline.Selenium/README.md).

To start one, `cueline init my-tutorials --driver selenium` writes a new xUnit v3 project on
`Cueline.Selenium.XUnit`, and in a folder with a test project (xUnit v3, NUnit or MSTest) `cueline init` asks
`Which library drives the browser?` first and adds the Selenium adapter when the answer is `selenium`
(or with `--driver selenium`). `cueline install browsers` has nothing to do in such a project, and
`cueline doctor` reports whether Chrome is there in place of Playwright's Chromium.
