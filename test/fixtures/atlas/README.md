# Atlas of Elsewhere — a readers' guide

Two stories on the reference site in [`test/site`](../../site/README.md), a fictional atlas in English and
Polish, filmed once per language. The site is copied beside the build output and opened from there, so a
run needs no network and the page never changes under a frozen case.

| Story | What it does | What it shows about Cueline |
|---|---|---|
| `ReadingAnEntry` | finds an entry, looks at its title and picture, goes to a section, opens the other language | a clip (an HTML animation from `.cueline/assets/intro.html`), an agenda, an inset photographed during the run with the search box boxed, a cover over the signed-in reader (`Redact`), a close-up, a step held on screen, a part off camera, chapters |
| `ReadingTwoEntries` | looks up one entry, opens a fresh browser and looks up another | two takes joined into one film, a close-up, a line of Playwright put on camera with `OnCamera` |

Both are also the conformance cases every Cueline SDK is held to (`test/conformance/`).

From the root of the repository:

```
dotnet build test/fixtures/atlas
cueline render test/fixtures/atlas/bin/Debug/net10.0/Atlas.Example.dll reading-an-entry
```

The voices are Piper's (`cueline install piper`): free, offline, no account.

## Why it is filmed twice

The site is a different page in every language: different words on the buttons, different section
names. A single recording could only ever be right for one of them, so the story says so, in one word:

```csharp
[CuelineStory(Order = 1, PerLanguage = true)]
public sealed class ReadingAnEntry : PlaywrightStoryTest
{
    protected override PlaywrightOptions Options => new() { Url = AtlasPage.Address(Language, "index.html") };
}
```

**A story with no words of its own on screen should not set this.** An application with one interface is
filmed once and dubbed, which is both cheaper and what the default does.

## Worth noticing in the page object

`AtlasPage` contains no language at all. It finds things by id and role, never by the words printed on
them, which is why one class works on every language of the site.

## Two ways to put an action on camera

- **Inheritance.** `AtlasPage` derives from `PlaywrightPageObject` and calls `ClickAsync(locator)`.
- **OnCamera.** The last step of `ReadingTwoEntries` points at the heading with no page object at all:
  `Page.Locator("#title").OnCamera(Camera).PointAtAsync()`.

The Selenium twin of `ReadingAnEntry` is in [`../atlas-selenium`](../atlas-selenium/README.md).
