# Getting started

## A story

```csharp
public sealed class HowToAddACustomer : PlaywrightStoryTest
{
    CustomersPage Customers => new(Stage);

    protected override IEnumerable<Step> Story() =>
    [
        Step.Do(() => Customers.OpenAsync())
            .Chapter("en", "How to add a customer")
            .Chapter("pl", "Jak dodać klienta")
            .Cue("en", "Open the customer list from the left-hand menu.")
            .Cue("pl", "Otwórz listę klientów z menu po lewej."),

        Step.Still()
            .Cue("en", "This is where everyone you design for lives.")
            .Cue("pl", "To tutaj trzymasz wszystkie osoby, dla których projektujesz."),

        Step.Do(() => Customers.AddAsync("Ada", "Lovelace"))
            .Cue("en", "Click Add, then type the name.")
            .Cue("pl", "Kliknij Dodaj i wpisz nazwisko."),
    ];
}
```

No identifier, no title, no test method. `how-to-add-a-customer` comes from the class name and the
film's title in each language from its first chapter.

**When the film's name is not its first chapter**, declare it. `[CuelineStory(Title = "...")]` is the
title in every language and `[CuelineTitle("pl", "...")]` the title in one; a film's title is, in this
order, `[CuelineTitle]` for its language, `[CuelineStory(Title)]`, the first chapter in that language,
the slug. A declared title always wins over a chapter — on the title card, in `cueline describe`, the
film's manifest and the index — and the chapter stays a chapter. Two `[CuelineTitle]` in one language
stop the story when it is read. In TypeScript, `{ title: '...' }` on the story wins over its chapters the
same way; a title per language is not there yet.

```csharp
[CuelineStory(Title = "How to add a customer")]
[CuelineTitle("pl", "Jak dodać klienta")]
public sealed class AddingACustomer : PlaywrightStoryTest { /* opens with .Chapter("en", "Going to the list") */ }
```

**What the film is about**, in a sentence or two, sits beside the title the same way:
`[CuelineStory(Description = "...")]` in every language and `[CuelineDescription("pl", "...")]` in one,
which wins there. Without one, the film's description is the first paragraph of its narration in that
language. Plain text — no links or hashtags; whoever publishes the film adds those. In TypeScript,
`{ description: '...' }` on the story, or `{ description: { en: '...', pl: '...' } }` for one per
language. Two `[CuelineDescription]` in one language stop the story when it is read.

```csharp
[CuelineStory(Description = "How to add a customer and find them again on the list.")]
[CuelineDescription("pl", "Jak dodać klienta i znaleźć go potem na liście.")]
public sealed class AddingACustomer : PlaywrightStoryTest { /* ... */ }
```

That is xUnit v3 (`Cueline.Playwright.XUnit`), the default. The same story runs on NUnit (`Cueline.Playwright.NUnit`,
with `[TestFixture]` on the class) or MSTest (`Cueline.Playwright.MSTest`, with `[TestClass]`), and desktop
stories have `Cueline.Desktop.XUnit`, `Cueline.Desktop.NUnit` and `Cueline.Desktop.MSTest`. Which package brings what: [Packages](#packages-and-the-supported-api).
`cueline render` works with
projects on VSTest and on Microsoft.Testing.Platform — see
[the note on test runners](../src/playwright/Cueline.Playwright.XUnit/README.md#test-runner).

## Start from nothing

```
dotnet tool install -g Cueline.Cli
cueline init my-tutorials --start https://localhost:5001 && cd my-tutorials   # your application's address
dotnet build
cueline install ffmpeg        # once per machine; skipped when ffmpeg is already there
cueline install browsers      # once per Playwright version
cueline install piper         # the free voice: Piper and the voices the project reads, no Python
cueline doctor                # what is still missing, with the command that fixes each thing
cueline render bin/Debug/net10.0/MyTutorials.dll how-to-get-started
```

Before it downloads anything, `cueline install piper` names the publisher, licence, size and restrictions
and asks; `--yes` accepts where nobody can answer. `cueline doctor` also starts the browser once, the way a
render does, and says when Cueline Voice can be used on this machine.

On a fresh machine, a coding agent can do all of this for you: [one prompt to paste](install/README.md)
installs what your technology needs (.NET or Node.js, Chrome, ffmpeg, the browser, the free voice) and
renders the first film.

**Windows 11 and Smart App Control.** With Smart App Control on, Windows may block `cueline.exe` the
first time it runs, because the program is not yet signed or known to Microsoft's reputation service.
Smart App Control has no exception for a single program, and every way of installing Cueline (the .NET
tool, npm, the archive of a release) puts a `cueline.exe` on the machine, so none of them is known to get
past it. What is left is to turn it off: Windows Security → App & browser control → Smart App Control
settings → Off. After recent Windows updates it can be turned back on in Windows Security, without
reinstalling; older Windows needs a reset or a reinstall for that (Microsoft's
[Smart App Control FAQ](https://support.microsoft.com/en-us/windows/smart-app-control-frequently-asked-questions-285ea03d-fa88-4d56-882e-6698afdb7003)).

The packages are on [nuget.org](https://www.nuget.org/packages?q=Cueline) and the TypeScript ones on
[npmjs.com](https://www.npmjs.com/org/cueline); the newest version is the top entry of
[CHANGELOG.md](../CHANGELOG.md).

**`cueline init` asks.** Run at a keyboard with nothing but a folder, it walks you through a few
questions — what you film (a web application, or a Windows desktop one), the test framework, the
address or program the story starts at, the languages and who reads each (piper, azure, elevenlabs,
google, openai, windows or cueline-voice, with a voice suggested for each), whether the film says its
narration is AI-generated, the highlight and click mark, the picture size, where
films go and how long the cache keeps things — and writes `cueline.json` from the answers. Every
question has a suggestion; Enter all the way down writes the same project as no questions at all.
With flags (`--framework nunit`, `--highlight outline`, `--scroll center`, `--target desktop`,
`--start https://my.app/` or `--start C:\Tools\MyApp.exe`, `--languages en,pl`), with `--yes`, or
without a keyboard (a pipe, CI) it asks nothing. A cloud voice chosen in the wizard is written as
the built-in engine — `{ "engine": "azure", "voice": "pl-PL-AgnieszkaNeural" }` — and the wizard
says which key it reads and where to put it (see [Voices](narration.md#voices)).

There is no demo: the first story, `Stories/HowToGetStarted.cs`, is a skeleton on your own
application. It opens `"url"` in `cueline.json` and checks, through `Pages/StartPage.cs`, that the page
has loaded. Without `--start` the `"url"` line is written commented out; set it to your application's
address before the first film. It is an xUnit project; `cueline init my-tutorials --framework nunit` (or `mstest`) writes
the same project for NUnit or MSTest.

**Playwright or Selenium.** `--driver selenium` makes the web project on Selenium WebDriver instead of
Playwright (`--driver playwright`, the default): it references `Cueline.Selenium.XUnit` alone — no
Playwright at all — and its first story is the same story on `SeleniumStoryTest` with a `SeleniumPageObject`
finding things with `By` (see [Selenium WebDriver](selenium.md#selenium-webdriver)). `cueline.json` is the same
for both. Selenium has an adapter for each framework (`Cueline.Selenium.XUnit`, `.NUnit`, `.MSTest`), so
`--driver selenium` works with `--framework xunit|nunit|mstest`. There is no `cueline install browsers` step: Selenium starts the Chrome on the
machine, and Selenium Manager fetches its driver on the first run.

## Add Cueline to tests you already have

Run `cueline init` in the folder of an existing test
project — the one Visual Studio's "xUnit Test Project" template or `dotnet new xunit` made, or any
xUnit, NUnit or MSTest project — and it adds Cueline to that project instead of writing a second one.
It says so in its first line, and asks only what the project does not already say: which library
drives the browser (`Which library drives the browser?`, `[playwright]` or `selenium`; asked first,
after the switch below when there is one), the languages and voices, whether the film says its narration is AI-generated, the look, the picture size, where films go, how long the cache keeps things, and whether to add
an example story. Then it shows every change before making it:

```
Shop.Tests.csproj is an existing xUnit v2 (xunit 2.9.3) test project: Cueline is added to it, no new project is made.

Cueline.Playwright.XUnit needs xUnit v3, and Shop.Tests.csproj is on xUnit v2 (xunit 2.9.3) — which is what Visual Studio's
and dotnet new's xUnit template still gives. [Fact], [Theory] and Assert stay as they are; code that uses
ITestOutputHelper needs 'using Xunit;' instead of 'using Xunit.Abstractions;', and IAsyncLifetime returns
ValueTask instead of Task (https://xunit.net/docs/getting-started/v3/migration). Switching changes this in the
project file:
  ~ xunit 2.9.3 -> xunit.v3.mtp-off 4.0.4
Switch the project to xUnit v3? (Y/n):
...
About to change Shop.Tests.csproj:
  ~ xunit 2.9.3 -> xunit.v3.mtp-off 4.0.4
  + Cueline.Playwright 2.1.1
  + Cueline.Playwright.XUnit 2.1.1
  = Microsoft.Playwright 1.66.1 comes with Cueline; nothing to add
and, beside it:
  + cueline.json
  + .cueline/.gitignore          keeps .cueline/cache/ out of git
  + .cueline/scripts/.gitkeep
  + .cueline/assets/.gitkeep
  + Films/HowToGetStarted.cs     the steps, and what is said over each
  + Films/StartPage.cs           the page, in the words the product uses
Make these changes? (Y/n):
```

- **The project file is edited, not rewritten**: only the lines shown change; comments, order,
  indentation, the byte order mark and the line endings stay. The Cueline packages take the version
  of the tool that adds them, and the adapter is the one for the framework found (`Cueline.Playwright.XUnit`,
  `Cueline.Playwright.NUnit`, `Cueline.Playwright.MSTest`). Playwright comes with Cueline; a `Microsoft.Playwright` of the
  project's own older than Cueline's is raised to it, since NuGet would refuse the downgrade. With
  Selenium the Selenium adapter of the framework found is added (`Cueline.Selenium.XUnit`,
  `Cueline.Selenium.NUnit`, `Cueline.Selenium.MSTest`), and an older `Selenium.WebDriver` of the
  project's own is raised the same way.
- **A framework too old for its adapter is offered a switch**, default yes: xUnit v2 to
  `xunit.v3.mtp-off` (and `xunit.runner.visualstudio` to 4 when it is older than 3), NUnit 3 to 5,
  MSTest 3 to 4 — the same versions a new project gets. "No" changes nothing. A project on .NET older
  than 10, one whose versions are kept centrally in `Directory.Packages.props`, or an xUnit v2 project
  with other v2-only packages (`xunit.extensibility.core`, `Microsoft.Playwright.Xunit`, `Verify.Xunit`, …) is told
  what to do by hand, with nothing changed.
- **Nothing is overwritten.** A `cueline.json`, `.cueline/` file or example file already there is kept
  and said to be; the example is left out whole rather than written half. The example goes in `Films/`,
  in the project's own namespace (`Shop.Tests.Films`).
- **Several test projects in the folder**: name one, `cueline init --project Shop.Tests/Shop.Tests.csproj`
  (or `cueline init Shop.Tests.csproj`).
- **A Playwright Test project in TypeScript** — a `package.json` that names `@playwright/test`, as
  `npm init playwright` leaves it — gets Cueline beside its tests, with no .NET project: `cueline.json`
  with `"test": { "command": "npx playwright test" }`, `.cueline/`, and an example story in TypeScript
  where `playwright.config` looks for tests. `package.json` is not touched; `cueline doctor` then checks
  Node.js, `@cueline/e2e` in `node_modules` and the browser the installed Playwright drives. See
  [Cueline for TypeScript](typescript/README.md#starting-cueline-init-and-cueline-doctor).
- **A desktop test project**: `cueline init --target desktop` in an xUnit, NUnit or MSTest project built for
  Windows (`<TargetFramework>net10.0-windows</TargetFramework>`) adds the desktop setup instead —
  only `Cueline.Desktop.XUnit`, `Cueline.Desktop.NUnit` or `Cueline.Desktop.MSTest`, nothing of a browser,
  after the same switch from xUnit v2, NUnit 3 or MSTest 3 — and a first story and its window (`Films/HowToGetStarted.cs`,
  `Films/MainWindow.cs`), which start the program given with `--start C:\Tools\MyApp.exe`, or name in a comment
  the `Launch` to set. At a keyboard,
  a project built for Windows is asked what it films; choosing the desktop asks for the program instead
  of the browser library. `--driver selenium` and a project not built for Windows are refused with
  nothing changed; the last is told what to put in `<TargetFramework>`. Next comes
  `cueline install ffmpeg`, not a browser.

Every question has a flag, for CI and for scripts: `--driver playwright|selenium`, `--languages en,pl`, `--engine azure`,
`--voice pl=pl-PL-MarekNeural` (`[language=][engine:]voice`, once per language), `--highlight`,
`--scroll`, `--click ripple|none|#rrggbb`, `--size 1920x1080`, `--films <folder>`,
`--retention <days>`, `--no-example`, `--no-switch`. Any of them means no
questions about the settings; `--yes` or no keyboard also skips the confirmation before an existing
project is changed. `--dry-run` prints the plan and changes nothing — for a new project too. Afterwards
`cueline doctor` names only what the machine still lacks (ffmpeg, a browser, a voice).

## What the installers do

So nothing is run on trust:

- `cueline install ffmpeg` — ffmpeg cuts the film together and records desktop windows; ffprobe,
  which comes with it, measures every spoken sentence. On Windows it runs
  `winget install --id Gyan.FFmpeg` (ffmpeg lands in
  `%LOCALAPPDATA%\Microsoft\WinGet\Packages\Gyan.FFmpeg_…\…\bin`, which winget adds to your PATH —
  open a new terminal afterwards); on macOS `brew install ffmpeg`; on Linux it prints the
  `sudo apt-get install ffmpeg` line for you to run, because it does not run sudo. When ffmpeg is
  already installed it says where, and does nothing.
- `cueline install browsers` — Playwright drives a real browser, but not the Chrome or Edge you
  browse with: each Playwright version is made for one Chromium build and downloads it once, into a
  shared folder (`%LOCALAPPDATA%\ms-playwright`, `~/Library/Caches/ms-playwright`,
  `~/.cache/ms-playwright`, or `PLAYWRIGHT_BROWSERS_PATH`). This reads the Playwright version from
  the project's build and installs exactly that build. The `playwright.ps1` a build leaves in `bin/`
  is Playwright's own script for the same thing, from Microsoft, and needs PowerShell 7;
  `cueline install browsers` needs nothing, because it runs the Node.js that ships inside Playwright.
  Build the project first: the version is read from `bin/`. A desktop project drives no browser, and
  gets nothing installed. Neither does a Selenium project: it says that Selenium Manager fetches the
  driver on the first run, and succeeds; `cueline doctor` there says whether Chrome is installed
  instead of checking for Playwright's Chromium.
- `cueline install piper` — Piper reads the narration on your machine: free, offline once a voice is
  downloaded, no account, and with this command no Python either. It downloads the ready-built
  program of Piper's last release ([rhasspy/piper](https://github.com/rhasspy/piper) 2023.11.14-2,
  for Windows x64 and Linux x64/arm64) and the voices `cueline.json` names, from
  [rhasspy/piper-voices](https://huggingface.co/rhasspy/piper-voices) on Hugging Face, into one
  folder per user (`%LOCALAPPDATA%\cueline\piper`, `~/.local/share/cueline/piper`,
  `~/Library/Application Support/cueline/piper`, or `CUELINE_PIPER_HOME`). **Every file is checked
  before it is used:** the program against a SHA-256 pinned in Cueline (the release publishes none),
  the voices Cueline suggests against SHA-256 pinned at one revision of the voice repository, any
  other voice against the size and hashes Hugging Face's API lists for that same revision (they come from
  the same place as the files, so `--dry-run` and the install say such a voice is not pinned); over HTTPS only, and a file that does not
  match is deleted with nothing installed. Each voice's licence is read from its model card, shown,
  and the card is kept beside the model; a voice whose card names Lessac, a dataset licensed for
  research only, is installed with a warning that says so. The built-in `piper` engine then finds both by itself — no
  PATH to edit, nothing under `"engines"`. `--voice pl_PL-gosia-medium` installs one voice;
  `--list pl` lists Piper's voices for a language (`+` installed, `*` suggested). On macOS the
  release's programs lack their libraries, so it says to `pipx install piper-tts` and still
  downloads the voices. Licences: [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md).

- `cueline install cueline-voice` (or `voice`, Windows only) — downloads and starts Cueline Voice, naming
  both downloads (about 13 MB and about 7 GB), their sites and licences first and asking before each;
  `--yes` agrees to both in advance. Only if you want it ([Narration](narration.md#cueline-voice)).

All three, and `cueline install cueline-voice` (Windows), take `--dry-run`: say what would be run, and run
nothing. `cueline doctor` names the fix
under every failed check — `run: cueline install ffmpeg`, `run: cueline install browsers`,
`run: install Piper and its voices: cueline install piper`, `run: cueline install piper --voice …`
for a voice not downloaded yet — and `cueline doctor --fix` runs those installers for you, each
after a yes; without a keyboard (CI) it only reports.

## The first render

On a real project, one command says the story, records it against the speech, and cuts a film per
language:

```
cueline render bin/Debug/net10.0/MyApp.Tests.dll how-to-add-a-customer
```

```
narration  18 clips · 0 already said · 18 spoken (436 characters) · 00:24
recording  HowToAddACustomer
film en     00:24 · 1 take(s) · 1 segment(s) · 9 clip(s) · 9 frame(s) → artifacts/…/en
film pl     00:24 · 1 take(s) · 1 segment(s) · 9 clip(s) · 9 frame(s) → artifacts/…/pl
```

Run it again and the narration costs nothing: `18 already said · 0 spoken`.

Out, under `artifacts/films`: `<story>-<language>.mp4`, subtitles (`.vtt`, and `.srt` for LinkedIn and editors), a written
step-by-step guide and a still picture of every step — from one run, for every language. Add
`--formats vertical,square` and the same run also writes a vertical and a square version for social media
([Vertical and square versions](social-formats.md#vertical-and-square-versions-for-social-media)).

Every render also reads the finished film, its guide pictures and subtitles for secrets and warns about
them (reading pictures runs on Windows only); see
[the secrets scan](render.md#before-publishing-scan-the-film-for-secrets). A narrated film says its
narration is AI-generated; `"markAiNarration": false` turns that off.

A film with chapters also gets `<story>-<language>.chapters.txt`: its chapters as YouTube wants them
in a description (`00:00 Intro`, `00:42 Installation`, …), ready to paste. YouTube shows chapters only
when there are at least three and each lasts ten seconds; the render warns when a film's do not, and
writes the file anyway.

Every film also gets `<story>-<language>.description.txt`: what the film is about, as plain text (UTF-8,
one paragraph) — the story's description, or the first paragraph of its narration — to put under the
video wherever it is published. The film's manifest (`.film.json`) carries the same text as
`"description"`, and the file's name as `"descriptionFile"`.

## Packages and the supported API

Install one adapter, `Cueline.<thread>.<framework>`; it brings the rest of its thread:

| Adapter | Brings |
|---|---|
| `Cueline.Playwright.XUnit`, `.NUnit`, `.MSTest` | `Cueline.Playwright` and `Cueline` (and `Microsoft.Playwright`) |
| `Cueline.Selenium.XUnit`, `.NUnit`, `.MSTest` | `Cueline.Selenium` and `Cueline` (and `Selenium.WebDriver`); no Playwright |
| `Cueline.Desktop.XUnit`, `.NUnit`, `.MSTest` | `Cueline.Desktop` and `Cueline`; `net10.0-windows` |
| npm `@cueline/e2e` | the TypeScript stories, on Playwright Test or Cypress |

Every thread writes the same [recording contract](contract/README.md) and is rendered by the same
`cueline`: the .NET tool `Cueline.Cli`, or the same program from npm (`@cueline/cli`), with no .NET on the
machine. The Windows desktop is C# only.

The supported API is what a story uses: `Story`, `Step`, the stages, the attributes and the settings you
set. What Cueline's own packages use to talk to each other (the contract file shapes in
`Cueline.Artifacts`, `RunFiles`, `StoryReader` and the like) is internal since 2.0 and not part of the API.
