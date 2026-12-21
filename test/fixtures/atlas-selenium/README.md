# Atlas of Elsewhere on Selenium WebDriver

The first story of the [Atlas example](../atlas/README.md), `ReadingAnEntry`, written on
**Selenium WebDriver** (`Cueline.Selenium.XUnit`) instead of Playwright: the same steps, the same words —
and so the very same `steps.json`, which the conformance suite holds it to, byte for byte.

From the root of the repository:

```
dotnet build test/fixtures/atlas-selenium
dotnet test test/fixtures/atlas-selenium     # a plain run: plays the story, records nothing
cueline render test/fixtures/atlas-selenium/bin/Debug/net10.0/Atlas.Selenium.Example.dll reading-an-entry
```

Chrome is started headless; Selenium Manager downloads its driver on first use. Filming needs ffmpeg.
The reference site (`test/site`) is copied beside the build output, so nothing is fetched from the network.

Compare the two page objects — `Pages/AtlasPage.cs` here and in `../atlas` — to see what changes when a
suite is on Selenium: `By` instead of a locator, `SeleniumPageObject` instead of `PlaywrightPageObject`.
The story itself changes in two words: its base class and its options.
