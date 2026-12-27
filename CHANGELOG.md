# Changelog

## 2.1.1

### Fixed

- **The key window saves the key on Linux and macOS.** The local page where `cueline mcp --beginner` asks for
  a voice provider's key could wait until its time ran out without saving the key, because the form sometimes
  never reached it outside Windows. It now runs on a small server of its own, with the same checks.
- **`cueline doctor` and recording keep going inside an AI assistant's sandbox.** A sandbox can forbid reading
  Windows settings, which stopped the whole check. What cannot be read is now reported as unknown with a warning
  that says to ask for permission to run outside the sandbox, and everything else is still checked.
- **Rendering no longer hangs with ffmpeg 9.1.** ffmpeg 9.1 changed the default coder of its AAC encoder, and the new one
  never finished the narration when sound followed silence, which almost every film has. Cueline now asks for the
  coder earlier versions used, so the sound of a film made with ffmpeg 9.0 or older is unchanged.
- **The key window answers when the key cannot be saved.** With a broken or read-only `secrets.json` the page kept
  loading; it now says that the key was not saved, and why.

### Changed

- **Releases try the npm package before publishing.** The release installs the packed npm package on Linux,
  gets the browser with `cueline install browsers` and takes a picture with `cueline shoot`; nothing is
  published if that fails. The checks on pull requests also install ffmpeg, so the film tests run there.
- **Releases run every check first.** A release publishes nothing unless its commit passes all the checks of a
  pull request, which now also run the unit tests on Windows, the browser tests and the Playwright and
  Selenium adapters with Chromium installed, plus the real Piper download and the xUnit template built
  against the packages of that release.
- **Docs:** `docs/architecture.md` has an "External dependencies" table, with the version of each
  package and program, or the floor your project may choose. Getting started says what to do when Smart App
  Control in Windows 11 blocks `cueline.exe`. Examples that named 2.1.0 name 2.1.1.

## 2.1.0

**If you cover data with `.Redact(...)` or `look.redact`, please update.** In 2.0.0 some data that was
meant to be covered could stay visible in a film, a guide picture or `failure.png`, in some cases without
a warning. Update, render those films again, and look through films, guides and failure pictures you have
already published or shared. On Windows, `cueline scan <film.mp4>` helps, but it does not replace
looking. If a password or key was visible, change it.

Safer films and an easier start. Nothing in the C# API, `cueline.json` or the contract files has to
change, but some behaviour does: see **Before you update**.

### Before you update

- **Scripts and CI that run `cueline install piper` need `--yes`.** Without it, and with nobody to answer,
  nothing is downloaded and the exit code is 1.
- **`"secretScan": { "mode": "fail" }` checks more.** It now also reads the subtitles, the description, the
  chapters and the guide's text, on every system, and the guide's pictures on Windows. On a finding it
  stops the render, sets the film aside and deletes the affected files beside it.
- **Renders on Windows take a little longer**, because the finished film is read for secrets.
- **Selenium with a driver of your own:** when a film covers data, Chrome has to run without site
  isolation, as `SeleniumOptions.Chrome` starts it; otherwise a frame the covers cannot reach stops the
  run. Cueline turns site isolation off only for a run `cueline render` asks for (filmed, photographed
  or measured), not for a plain test run.
- **Every narrated film is marked as AI-generated**, also one read by an engine of your own in
  `"engines"`. If a person recorded the narration, set `"markAiNarration": false`.
- **A program named without a folder is no longer found in the project folder on Windows.** Put it on
  the `PATH` or give its path.

### Added

- **Cueline Voice.** The `cueline-voice` engine reads Polish and English with the voices `cv-*` of
  [Cueline Voice](https://github.com/cueline/cueline-voice/releases/latest), a program you install and run on your own
  computer. It needs 64-bit Windows on an Intel or AMD processor, 16 GB of memory, 11 GB of free disk
  space and an NVIDIA graphics card with 12 GB of memory (compute capability 7.5 or higher) and driver
  580 or newer. A film whose narration is all cached renders without it.
  When the program is busy, Cueline waits for up to about two minutes, as its `Retry-After` says, and a missing speech model is named with what to do. Install it with
  `cueline install cueline-voice` (or `voice`), Windows only; it names both downloads, their sites and licences first, asks before each, and `--yes` agrees to both.
- **Windows voices.** The `windows` narrator engine speaks with the voices installed in Windows (for
  Polish: Paulina, Adam), offline: `"engine": "windows", "voice": "Paulina"`. It is never the first
  choice: Microsoft does not state clearly whether these voices may be used in published films, so check
  its terms. It does not switch language inside a sentence, has no speaking styles and gives no word
  timings. There is no engine for the macOS system voices: Apple's licence does not allow that use.
- **`cueline doctor` starts the browser once**, the way a render does (Playwright .NET, Selenium, Node),
  and says plainly when it cannot start, with a hint for runs inside an AI agent's sandbox. A slow first
  Selenium driver download is a warning, not a failure.
- **Voice advice.** `cueline init`, `cueline doctor` and `suggest_voice`, a new tool of
  `cueline mcp --beginner`, say when Cueline Voice can be used here; Piper stays the default. Voices whose use in a published film needs a
  check (`pl_PL-gosia-medium` and other Lessac-based Piper voices, Windows voices) say so.
- **Terms you should know.** Cueline says that OpenAI shuts down the text-to-speech models it uses on
  6 January 2027, and the docs say that Azure's free F0 tier is for trying voices: publishing needs the
  paid S0 tier.
- **A film from pictures**: a new page of the agent guide (English and Polish) shows how to make a
  vertical film from photos with slow zooms, captions, narration, music and a closing card, with
  `cueline render` alone.

### Changed

- **The secret scan is on by default, as a warning.** It reads the text in the finished film, the guide
  pictures, the subtitles, the description, the chapters, the guide's text and `failure.png`, and warns
  about passwords, API keys, tokens, e-mail addresses, card numbers, IBANs, PESEL and NIP. It knows more
  shapes of keys than before. Reading pictures needs OCR, so that runs on Windows only and is skipped with
  a note elsewhere; the text beside the film is read on any system. Turn it off in `cueline.json` with
  `"encoding": { "secretScan": { "mode": "off" } }`; `"fail"` sets a film with a finding aside and stops
  the render. `failure.png` only ever gives a warning.
- **Narration is marked as AI-generated.** A narrated film's MP4 carries `ai_generated=narration` and a
  sentence naming the narrator in its comment, and its description ends with the same in a sentence.
  `cueline init` asks when it asks its other questions; otherwise the narration is marked.
  `"markAiNarration": false` turns off both. It is about the narration only.
- **Piper asks first.** Before `cueline install piper` downloads anything it names the publisher, licence,
  size and restrictions, and asks (`--yes` accepts where nobody can answer). Every voice now comes from one
  fixed revision. The docs say which Piper each system gets: release `2023.11.14-2` on Windows and Linux,
  `pipx install piper-tts` on macOS.
- **Licence texts travel with the packages:** `THIRD-PARTY-NOTICES.md`, the .NET runtime's notices, the
  .NET Library License in Windows builds with the runtime, the Windows SDK licence in `ocr/`, and the
  notices of bundled libraries. The npm Windows platform packages say `SEE LICENSE IN`.
- **Releases** publish from the `release` environment, to npm through trusted publishing, with GitHub
  Actions pinned to commits; nothing is published if a package lacks a licence file.
- **Hints say `npx --no-install cueline`.** The unscoped npm package `cueline` belongs to another project;
  `--no-install` makes sure npx runs the `@cueline/cli` you installed and never downloads anything else.
  The docs say the same.
- **MCP for people who do not program** (`cueline mcp --beginner`): before creating a project the agent
  asks, one question at a time, where to keep the films (it suggests `Documents\Cueline`), the story
  language and the narrator. One project holds many films. The server finds the project in
  `Documents\Cueline` when it starts elsewhere; `create_project` accepts a full path.

### Fixed

- **Redaction reaches more of the page.** `.Redact(...)` covers elements inside Shadow DOM (web
  components), and a cover added in a step reaches frames that were already loaded (Playwright, Selenium
  and Playwright Test with `@cueline/e2e/playwright`). `failure.png` of the Playwright Test measuring run
  is covered too. Cypress films still cannot cover data: a story that asks for it is refused.
- **No silent gaps in redaction.** A CSS selector the page cannot read, or a desktop control that is not
  found, now gives a warning naming it; the other covers still apply. One unreadable selector no longer
  stops all the others from covering. On the desktop, looking for a control that is not there
  never delays the other covers, and a control that shows up later is covered as soon as it is found.
- **Covers stay on top and in place.** Covered data inside a modal `<dialog>`, a popover, a fullscreen
  element or a layer drawn above the page is covered above it, not under it. Covers follow CSS `zoom` and
  transforms of the page, appear in the same frame as an element added to the page, and a pattern finds an
  e-mail address split by inline markup or a `<br>`. The limits that remain are in the redaction docs.
- **Selenium covers frames from their first frame.** Frames, including ones from another site, get their
  covers as they load, and they are checked before every shot, not only at the end. A frame the cover
  script should reach and did not stops the run, with the reason in `failure.json` and the console.
- **A frame where no script may run is covered whole.** In a film that covers anything, an `<iframe>`
  sandboxed without `allow-scripts` is covered as one block from its first frame (Playwright, Selenium and
  Playwright Test), with a warning
  naming it. A frame sandboxed by a `Content-Security-Policy: sandbox` header instead of the attribute is
  not recognised: cover its `<iframe>` with a selector. Patterns also read `placeholder` text and the chosen option of a `<select>`.
- **The secret scan reads the start and the end.** Besides scene changes and one frame every 3 seconds it
  reads the first frame after the fade-in and the last frame, so a short film is no longer read only while
  it is black.
- **Programs are found where they are installed.** On Windows Cueline starts `ffmpeg`, `node`, `piper`,
  `dotnet`, `cmd`, `powershell`, `nvidia-smi` and the rest by their full path (its own folders, System32,
  absolute `PATH` entries), never from the current or project folder.
- **Less text leaves your machine unchecked.** Secrets in error messages and test output are hidden
  (`[hidden]`) in `failure.json`, the console and MCP answers. A private key printed over many lines is hidden whole. The .NET side hides what the secret scan
  finds, including card numbers, IBANs, PESEL and NIP; the npm package hides passwords, keys, tokens,
  e-mail addresses and the user name in home folder paths, not card numbers, IBANs, PESEL or NIP. When a cloud voice is used, Cueline says
  once per render that the narration text goes to that provider. A wrong value in
  `GOOGLE_APPLICATION_CREDENTIALS` is no longer printed. Voice provider requests no longer follow
  redirects.
- **The npm package carries the Playwright driver** that title cards, captions, HTML clips and `cueline shoot`
  need; in 2.0.0 these failed with *Driver not found*.
- `--help` after any command only prints help (exit code 0), so `cueline install <tool> --help` downloads
  nothing. An unknown command is an error.
- `cueline doctor` reports a Cueline Voice that is installed but not running as a warning.
- A story name or language that does not fit a safe shape is refused before it goes into the test
  command.
- A `\u` escape in a lenient JSON file must have four hexadecimal digits, and the error points at the
  right column.
- When the desktop frame guard stops a film, the story's test gets a `CuelineException` it can catch
  (it was an internal type the test could not name).

## 2.0.0

The first release on nuget.org and npm. It cleans up the public C# API before it is frozen, so a project on
1.x changes some names and signatures: see **Migrating from 1.x** below. `cueline.json` keys (in
milliseconds and seconds, as before), command-line options, the contract files and the TypeScript
packages keep their shape; what is under **Added** only adds to them.

### Breaking changes

- **New package names.** The Playwright adapters are `Cueline.Playwright.XUnit`, `Cueline.Playwright.NUnit`
  and `Cueline.Playwright.MSTest` (were `Cueline.XUnit`, `Cueline.NUnit`, `Cueline.MSTest`), beside
  `Cueline.Selenium.*` and `Cueline.Desktop.*`; the namespaces follow. `Cueline.Artifacts` is no longer a
  package: what a story needs of it is in `Cueline`. Change the `PackageReference` and the `using`;
  `cueline init` writes the new names.
- **Only what a story uses is public.** About 110 types that only Cueline's own packages used to talk to
  each other — the contract file shapes in `Cueline.Artifacts` (`ProjectConfig`, `StepsDocument`,
  `FilmFiles`, …), `RunFiles`, `StoryReader`, `ControlCrop`, the slates — and the `From(...)` factories
  that read them are internal.
- **The Playwright types carry the Playwright prefix**, as the Selenium and Desktop ones always did
  (`PlaywrightSession`, `PlaywrightOptions`, `PlaywrightStage`, `PlaywrightPageObject`, …), and **the story
  base classes end in `StoryTest`** in all nine adapters: `PlaywrightStoryTest`, `SeleniumStoryTest`,
  `DesktopStoryTest`. (`PlaywrightTest` would collide with Microsoft.Playwright.NUnit and .MSTest.) The
  core (`Step`, `Story`, `Tempo`, `ICamera`, the attributes) keeps its names.
- **Times are `TimeSpan`** in the C# API instead of `int …Ms` and `double seconds`: `Tempo`, `OutlineLook`,
  `Step.Hold`/`Clip`/`Agenda`, `SlateHold`, the timeline records, `ICursor.MoveToAsync`, the looks'
  `ScrollToAsync`, `ById`/`ByName`.
- **Every public `…Async` method a story calls** — camera, cursor, looks, sessions, runs, page-object
  helpers — **takes an optional `CancellationToken`** and passes it on; an implementation of `ICamera`,
  `ICameraTarget`, `ICursor`, `IScene`, `IPlaywrightLook` or `ISeleniumLook` adds the parameter. The test
  framework's token reaches the story, so a test timeout stops it.
- **One shape for all nine adapters, runs and options.** Every adapter derives from `StoryTest<TOptions,
  TStage>`: the framework calls `SetUpStoryAsync` and `TearDownStoryAsync` (xUnit's `IAsyncLifetime` is
  implemented explicitly over them), and a story overrides `BeforeOpenAsync`, `ArrangeAsync` and
  `AfterCloseAsync`. `PlaywrightRun`, `SeleniumRun` and `DesktopRun` derive from `StoryRun<TOptions,
  TStage>` and are `IAsyncDisposable`; their options derive from the `StoryOptions` record.
  `CuelineException` is no longer sealed and has one constructor.
- **One constructor** for `PlaywrightStage`, `SeleniumStage`, `PlaywrightLook`, `SeleniumLook` and
  `PlaywrightCursor`, with optional parameters. `SeleniumLook` is sealed; a look of one's own implements
  `ISeleniumLook`.
- **One way to act on a desktop control**, through the camera: `camera.ClickAsync(element)` or
  `element.OnCamera(camera).ClickAsync()`. `DesktopOptions` names the process `ProcessName` and the click
  mark `Click`, like the browser options.
- **The speech keys' names from before 1.0 are no longer read:** `CUELINE_SPEECH_KEY`,
  `CUELINE_SPEECH_REGION` and `speech:apiKey` / `speech:region` (also nested as `"speech": { … }` in a
  user-secrets store). Use `CUELINE_AZURE_SPEECH_KEY` and `CUELINE_AZURE_SPEECH_REGION`. The services' own
  names (`ELEVENLABS_API_KEY`, `OPENAI_API_KEY`, `GOOGLE_APPLICATION_CREDENTIALS`) are still read.
- **The machine-wide speech cache `~/.cueline/speech` is no longer read.** A project keeps its clips in
  `.cueline/cache/speech` (or `cacheDirectory`); a clip only in the old folder is said again once. To keep
  them, copy the old folder's files into the project's cache before the first render.
- **A paragraph with `[[lang:…]]` in a lower-case language** (`[[lang:en-us|…]]`) is no longer looked up
  in the speech cache a second time under that spelling: it is said once more and kept under `en-US`.
- **`cueline init` writes no demo any more.** Without `--start` the web story is a first look at the start
  page of your own application — `"url"` in `cueline.json` is written commented out, to be set before the
  first film — and the desktop story leaves `Launch` to be set in its options; there is no demo on a public
  site or a program of Windows any more, and its page objects (`SearchPage` and the desktop demo's
  window) and sentences are gone. `--start <url|program>` names your application, as before. The wizard
  suggests nothing for the address or the program (Enter leaves it to be set later), and MCP
  `create_project` without an address does the same.
- **`InsetBox` is `PixelRect`**: the box an inset picture draws (`InsetPicture.Highlight`,
  `InsetPicture.FromPng(png, highlight: …)`) is the one rectangle of whole pixels Cueline also uses
  inside, with the same `X`, `Y`, `Width` and `Height`. `TargetBox` (pixels that may fall between them,
  and the point the cursor goes to) and `RedactArea` (the page's viewport pixels, like the TypeScript
  package's `RedactArea`) keep their names.
- **The lexicon ignores case.** An entry is found however the story writes the word, the same in every
  culture: `"MEPS": "Meps"` also says `meps` and `Meps`, and a word written in capitals takes an ending in
  capitals (`MEPSY` is `MEPS` with *y*, said *Mepsy*). Of two entries that differ only in case, the one
  written exactly as the text wins; a longer entry still beats a shorter one with an ending. A spelled
  entry (`"spell": true`) is found only as written, so `NIP` never spells "nip", and the new
  `"matchCase": true` keeps any entry to its written case. `cueline lexicon pls` writes a grapheme for
  each case (as written, small letters, a capital first, capitals) and the ElevenLabs dictionary sends
  `"case_sensitive": false`, both only for entries found in any case. Headwords kept only for a
  sentence's first word (`"Trefony"` beside `"trefony"`) can go; an entry that must not touch the same
  letters in another case needs `"matchCase": true`.
  A word in `"lexicon"` or a later `lexiconFiles` file also replaces an earlier one written in another
  case (`zorbic` in `cueline.json` replaces `Zorbic` from a shared file), unless either entry matches case.

### Migrating from 1.x

| 1.x | 2.0 |
|---|---|
| packages `Cueline.XUnit`, `Cueline.NUnit`, `Cueline.MSTest` | `Cueline.Playwright.XUnit`, `Cueline.Playwright.NUnit`, `Cueline.Playwright.MSTest` |
| package `Cueline.Artifacts` | none: `Cueline` brings what a story needs |
| `Session` | `PlaywrightSession` |
| `SessionOptions` | `PlaywrightOptions` |
| `Stage`, `IStage` | `PlaywrightStage`, `IPlaywrightStage` |
| `Look`, `ILook` | `PlaywrightLook`, `IPlaywrightLook` |
| `Cursor` | `PlaywrightCursor` |
| `BrowserInsets` | `PlaywrightInsets` |
| `BrowserRedactions` | `PlaywrightRedactions` |
| `StoryRun` | `PlaywrightRun` |
| `PageObject` | `PlaywrightPageObject` |
| `Cueline.XUnit/NUnit/MSTest.CuelineTest` | `Cueline.Playwright.XUnit/NUnit/MSTest.PlaywrightStoryTest` |
| `Cueline.Selenium.XUnit.SeleniumTest` | `SeleniumStoryTest` |
| `Cueline.Desktop.XUnit/NUnit.DesktopTest` | `DesktopStoryTest` |
| `Slate`, `SeleniumSlate` (and `Slate.Colour`) | internal |
| `Cueline.Artifacts.*` (`FilmFiles`, `ProjectConfig`, …), `RunFiles`, `StoryReader`, `ControlCrop` | internal |
| `ClickMark.From`, `ClickMark.Branded`, `OutlineLook.From`, `RedactLook.From`, `ProjectRoot.PathsFrom`, `ProjectRoot.ConfigFor`, `ProjectRoot.ClearFilmFolder` | internal |
| `ProjectRoot.ArtifactFolder`, `ProjectRoot.FilmsFolder` | removed; the folders are `paths.cache` and `paths.films` |
| `Recording.DirectoryFor`, `Recording.FolderFor`, `Recording.FramesFolderFor` | internal |
| `SeleniumLook` (inheritable, `virtual` methods) | `sealed`; implement `ISeleniumLook` |
| `ISeleniumStage.Look` of type `SeleniumLook` | of type `ISeleniumLook` |
| `SeleniumLook.Hidden` | `ISeleniumLook.Hidden` |
| `new PlaywrightStage(page, tempo, drawn, highlight, scroll, click, outline)` and its six shorter overloads | `new PlaywrightStage(page, tempo: …, drawn: …, highlight: …, scroll: …, click: …, outline: …)` |
| `new SeleniumStage(driver, tempo, highlight, scroll, click)` | `new SeleniumStage(driver, tempo, highlight: highlight, scroll: scroll, click: click)` |
| `new PlaywrightLook(page, highlight, scroll, outline)` and overloads | one constructor, optional `highlight`, `scroll`, `outline` |
| `new PlaywrightCursor(page)`, `new PlaywrightCursor(page, click)` | `new PlaywrightCursor(page, click: null)` |
| `PlaywrightOptions.ShowCursor` | internal |
| `BrowserInsets.DefaultPadding`, `SeleniumInsets.DefaultPadding`, `DesktopInsets.DefaultPadding` | `InsetSource.DefaultPadding` |
| `DesktopOptions.Process` | `DesktopOptions.ProcessName` |
| `DesktopOptions.ClickMark` | `DesktopOptions.Click` |
| `element.ClickAsync(stage)`, `PointAtAsync(stage)`, `TypeAsync(stage, text)`, `LightAsync(stage)` | `stage.Camera.ClickAsync(element)`, `PointAtAsync(element)`, `TypeAsync(element, text)`, `LightAsync(element)` |
| `ById(id, timeoutMs: 5000)`, `ByName(name, timeoutMs: 5000)` | `ById(id, timeout: TimeSpan.FromSeconds(5))`, `ByName(name, timeout: …)` |
| `Tempo.TypingDelayMs`, `CursorTravelMs`, `PauseAfterStepMs`, `ScrollMs` | `Tempo.TypingDelay`, `CursorTravel`, `PauseAfterStep`, `ScrollDuration` (`TimeSpan`) |
| `OutlineLook(r, g, b, widthPx, holdMs, fadeMs)`, `.HoldMs`, `.FadeMs` | `OutlineLook(r, g, b, widthPx, hold, fade)`, `.Hold`, `.Fade` (`TimeSpan`) |
| `OutlineLook.MaxMs` | internal |
| `PlaywrightOptions`/`SeleniumOptions`/`DesktopOptions.SlateHoldMs` | `.SlateHold` (`TimeSpan`) |
| `Step.Hold(int ms)`, `Step.HoldMs` | `Step.Hold(TimeSpan duration)`, `Step.HoldDuration` |
| `Step.Clip(file, seconds: 4)`, `Step.ClipSeconds` | `Step.Clip(file, length: TimeSpan.FromSeconds(4))`, `Step.ClipLength` |
| `Step.Agenda(seconds: 5)` | `Step.Agenda(length: TimeSpan.FromSeconds(5))` |
| `Take.StartedAtMs`, `ClosedAtMs`, `SlateEndedAtMs` | `Take.StartedAt`, `ClosedAt`, `SlateEndedAt` (`TimeSpan`) |
| `TimelineStep.StartMs`, `ActionEndMs`, `EndMs` | `TimelineStep.Start`, `ActionEnd`, `End` (`TimeSpan`) |
| `TimelineCut.FromMs`, `ToMs` | `TimelineCut.From`, `To` (`TimeSpan`) |
| `Intrusion.AtMs`, `Intrusion.Clock(int ms)` | `Intrusion.At`, `Intrusion.Clock(TimeSpan at)` |
| `Intrusion.Take` | `Intrusion.TakeIndex` |
| `RecordedFrames.LongestGapMs` | `RecordedFrames.LongestGap` (`TimeSpan`) |
| `PlayOptions.NarrationMs`, `ActionMs`, `WordMarksMs` | `PlayOptions.Narration`, `ActionDurations`, `WordMarks` (`TimeSpan` values) |
| `ICursor.MoveToAsync(x, y, int durationMs)` | `MoveToAsync(x, y, TimeSpan duration, CancellationToken cancellationToken = default)` |
| `IPlaywrightLook`/`ISeleniumLook.ScrollToAsync(element, int durationMs)` | `ScrollToAsync(element, TimeSpan duration, CancellationToken cancellationToken = default)` |
| Every other public `…Async(…)` a story calls (`ICamera`, `ICameraTarget`, `IScene`, sessions, runs, camera extensions) | `…Async(…, CancellationToken cancellationToken = default)` |
| A method group passed for a `Func<…, Task>` (`TakeStill = session.TakeStillAsync`) | a lambda (`(step, marks) => session.TakeStillAsync(step, marks)`) |
| NUnit and MSTest `OpenTheBrowserAsync`, `CloseTheBrowserAsync`; desktop NUnit `OpenTheApplicationAsync`, `CloseTheApplicationAsync` | `SetUpStoryAsync`, `TearDownStoryAsync` |
| xUnit adapters' public `InitializeAsync`, `DisposeAsync` | `SetUpStoryAsync`, `TearDownStoryAsync` (`IAsyncLifetime` explicit) |
| `BeforeBrowserAsync()` in the browser adapters | `BeforeOpenAsync()`, in all nine adapters |
| `Cueline.Desktop.XUnit.DesktopTest.AfterApplicationClosedAsync()` returning `ValueTask` | `AfterCloseAsync()` returning `Task`, in all nine adapters |
| `PlaywrightRun`, `SeleniumRun`, `DesktopRun` with `CloseAsync()` only | also `IAsyncDisposable` (`await using`) |
| `Story` (a class) | a `sealed record`; its title, description, line and release are trimmed when read |
| `InsetBox` | `PixelRect` (the same `X`, `Y`, `Width`, `Height`) |

### Added

- **A lexicon form can carry its own `ipa`.** In `forms`, a form is a string (what to say, as before) or
  `{ "say": "...", "ipa": "..." }`. A form with an `ipa` is a headword of its own with that `ipa`: found the
  way a headword is, read as a phoneme by Azure, Google and ElevenLabs `eleven_flash_v2` (its `say` as the
  fallback), exported by `cueline lexicon pls` and in the ElevenLabs dictionary like an entry, and no
  longer warned about when it has phonemes. See [Pronunciation](docs/pronunciation.md#forms-with-their-own-ipa).
- **NUnit and MSTest for Selenium, MSTest for the desktop**: `Cueline.Selenium.NUnit`,
  `Cueline.Selenium.MSTest` and `Cueline.Desktop.MSTest`, so every driver has all three frameworks. The
  story repeats `[TestFixture]` or `[TestClass]` on its class. `cueline init` writes them too
  (`--driver selenium --framework nunit|mstest`, `--target desktop --framework mstest`), in a new project
  and in one Cueline is added to.
- **A plain description beside every film.** `[CuelineStory(Description = "...")]` in every language and
  `[CuelineDescription("pl", "...")]` in one; in TypeScript `{ description: '...' }` or `{ description: { en:
  '...', pl: '...' } }`. Without one, the first paragraph of the narration stands in. The cut writes
  `<slug>-<language>.description.txt` (plain text, UTF-8 without a BOM, one paragraph), the film's
  `.film.json` carries `description` and `descriptionFile`, `cueline describe` shows it, and `steps.json`
  gets an optional `descriptions` (absent when the story declares none, so other files are unchanged). The
  MCP server asks the person for the sentence and writes it into the story.
- **A fifth voice: OpenAI (`"engine": "openai"`).** `gpt-4o-mini-tts` unless the voice names a `model`;
  its built-in voices (`marin`, `coral`, …) speak every language and are its catalogue in `cueline
  voices`. The language and the voice's `style` go to the model as instructions; `rate` is its speed
  (25–400%). Key: `CUELINE_OPENAI_API_KEY`, or `OPENAI_API_KEY`. Text only: the lexicon's `say` reaches it,
  IPA does not. `cueline init`, `create_project` and `connect_voice` offer it.
- **Azure Dragon voices switch language inside a sentence.** `pl-PL-Agnieszka:DragonLatestNeural` and the
  other multilingual `:Dragon…` voices get `[[lang:en-US|pull request]]` and a lexicon entry's `"lang"` as
  `<lang>` instead of a warning.
- **MCP for a person who does not program: `cueline mcp --beginner`.** The server starts in any folder,
  with no project yet, and adds `create_project` (every setting defaulted, the free Piper voice),
  `setup_film` (name, logo, colours, how a step is shown, music, languages and voice, written into
  `cueline.json` with its comments kept), `connect_voice` (a window on the person's computer for the
  Azure, ElevenLabs, Google or OpenAI key, saved in the `cueline` key store and never passed through the
  chat), `open_film` and `film_from_document`: a Markdown file becomes a narrated film (`#` the title, each
  `##` a board whose list items appear one by one, the paragraphs what the narrator says; `<name>.<lang>.md`
  adds a language, `<!-- scene: file.html -->` shows an agent's own scene). Its instructions make the agent
  ask one question per reply, with a default, in the person's language, and show no code. It finds its
  project again when started in the folder above, and `render` builds a project that was never built.
- **MCP offers a shared lexicon: `shared_lexicon`.** Right after `create_project` the beginner's agent
  explains what a shared lexicon is — one file with the words of the person's trade, said the same way in
  every project — and, after a yes, the tool makes `~/.cueline/lexicon.json` (or the file named) with an
  empty list for each language and adds it to `"lexiconFiles"`. A file that is already there is only
  linked, never changed; one that is not a lexicon is refused and `cueline.json` is left as it was.
- **MCP for every project:** `voices` takes `engine` (list Azure's voices before `cueline.json` names an
  engine) and `voice` with `language` (one sample sentence, saved as a file); `lexicon_check` takes
  `sentence` and `language` (what the voice will be sent, free); the instructions point at the settings
  schema (`cueline://schema/cueline.json`) before `cueline.json` is changed.
- **[Pronunciation](docs/pronunciation.md), a practical page:** when `say` is enough and when `ipa` or
  `spell` is needed, the Polish sounds and stress in IPA, which engines read phonemes (Azure, Google,
  ElevenLabs with `eleven_flash_v2`) and which get the `say`, how to hear a word with `cueline lexicon show`
  and `cueline voices --sample`, and a worked entry, on a made-up word, for a word of the narrator's language said as English.
- **A guide for coding agents**, [docs/agent-guide](docs/agent-guide/README.md): writing stories, scenes
  and animations that record smoothly, render and its checks, MCP. `cueline mcp` serves each part as
  `cueline://docs/agent-guide/<part>`, and the prompt `make_scene` asks for an animated scene or board with
  those rules and the project's frame rate.
- **Takes are recorded at the film's frame rate** (`"encoding.fps"`), in the browser and on the desktop,
  instead of 25 frames a second cut at 30, which repeated every sixth frame. `StoryOptions.Fps` (on
  `PlaywrightOptions`, `SeleniumOptions`, `DesktopOptions`) sets it for one story. The cut prints, for each
  browser take, the frames sent, dropped and repeated and the longest gap; the timeline keeps them as
  `"frames"`.
- **The smoothness check.** After the cut, the film's recorded stretches are read again (small and grey,
  seconds for minutes of film) for frames repeated on a beat in the middle of motion and a picture frozen
  over 120 ms between motion. A film that jerks is kept with a `WARNING:`; `--strict` on `render` and `cut`
  sets it aside and fails.
- **`Step.Clip` with `{lang}` takes a page too**, filmed once per language, not only a video.
- **One rule for language codes (BCP 47), everywhere.** `cueline.json`, `--lang`, `cueline init`, the MCP
  tools, `Step.Cue`, `Step.Chapter`, `[CuelineTitle]`, `[[lang:…]]` and the lexicon take any spelling
  (`pt_br`, `PT-BR`) and use one form, `pt-BR`. Codes already in that form name the same files and hit the
  same speech cache as before; a film named `-pt-br` is found and replaced as `-pt-BR`. A code that is not
  a language (`"english"`) stops the story before recording, naming the step.
- **The documentation online, <https://cueline.maybesolutions.com/docs/>:** an overview, which thread to use, a quick start for every
  thread and framework, the architecture with three diagrams, and `cueline.json` key by key. The NuGet and
  npm packages name it as their project page.
- **Packages:** symbol packages (`.snupkg`) for the libraries; the `cueline` tool packages carry
  `THIRD-PARTY-NOTICES.md`, which lists everything of others Cueline redistributes; package tags name each
  package's own driver; npm packages link the repository's issues.
- **Dependencies at their latest releases:** Microsoft.Playwright 1.66.1, Selenium.WebDriver 4.55.0,
  ModelContextProtocol.Core 2.5.0; in the projects `cueline init` writes, Microsoft.NET.Test.Sdk 18.13.0,
  xunit.v3.mtp-off 4.0.4, xunit.runner.visualstudio 4.0.2 and NUnit3TestAdapter 6.4.0. The GitHub action
  uses `actions/cache@v6`, `actions/setup-dotnet@v6` and `actions/upload-artifact@v7` (runner 2.327.1 or
  later on a self-hosted runner).
- **`cueline install piper`** says when a voice is not pinned in Cueline (its hashes come from Hugging Face).

### Fixed

- `cueline whats-new 2.4` makes its film again: the version's dots were in the story's slug, which a
  film's name cannot hold, so every version with a dot was refused. The film is now
  `whats-new-2-4`. A regional language (`pt-BR`), from `--lang` or `cueline.json`, no longer leaves out
  every story.
- `"files": null` in an entry of `"index.extra"` no longer stops `cueline index`: the page leaves that
  folder out and says why, and `cueline doctor` names it.
- `cueline render` says a stutter's beat in English: "every 21st frame", not "every 21th frame".
- The MCP tools take a slug written with capitals, as `[CuelineStory(Slug = "...")]` may publish it; a
  slug with a `.`, which no film can be named by, is refused when the tool is called, not at the cut.
- A camera click on a link that opens another page no longer fails the recording when the page arrives
  before the cursor is released: Playwright names its call before "Execution context was destroyed",
  which the check for it missed. A local page hit it every time.
- `cueline render --story ../evil` (a story name that is a path) is said as one sentence with exit code 1,
  not reported as a bug in Cueline with exit code 2.
- A `steps.json` written by a project's own tests (`"test.command"`) that names a language which is not a
  code is refused where it is read, naming the file and the value, instead of being reported as a bug in
  Cueline from deep inside the cut, the guide, `cueline describe` or `cueline lexicon check`.
- A `steps.json` written by a project's own tests with no `"steps"` (or `"steps": null`) is refused where it
  is read, naming the file, instead of being reported as a bug in Cueline.
- `cueline describe --json` keeps one shape: a story whose film cannot be placed (a line that is not in
  `cueline.json`, said in its `"problems"`) now has `"descriptions"` and `"lastRender": null` too, as every
  other story does.
- A `steps.json` left by a run before languages were canonical keeps the description written under `en-gb`:
  it is read as `en-GB`, as the titles already were, instead of being passed over for the first line of the
  narration.
- A missing `dotnet`, test program or desktop application ends with a Cueline message instead of a Windows
  error.
- Colours are read strictly: `"# abc"` and `"##abc"` are refused with "write it as #rrggbb or #rgb" instead
  of becoming another colour.
- A desktop recording that ffmpeg did not finish (an error, or killed because it would not stop) fails the
  story with ffmpeg's last lines instead of being cut into a film. Input Windows refuses (a locked desktop,
  a UAC prompt) fails the step instead of filming a click that never happened.
- The desktop MSTest and NUnit adapters play one desktop story at a time, as the xUnit adapter does, also
  when the assembly runs tests in parallel; the xUnit desktop adapter lets the next story run after one
  fails to start.
- A sandboxed test stopped on its time limit no longer races its own exit.
- Speech services: a `Retry-After` given as a date is waited out as asked; a busy service's message no
  longer counts attempts it may not have made; ElevenLabs word timings keep a literal `<`.
- A compilation of many films reads its filter graph from a file when it is too long for a Windows command
  line, as a single film already did.
- The Piper voice list and the installed voices come from the same pinned revision.

The examples moved out of this repository and build against the released packages. The conformance cases
are recorded on a reference site of the repository's own (`test/site`, a fictional atlas in English and
Polish that needs no network), from the stories in `test/fixtures/atlas` and `test/fixtures/atlas-selenium`
(cases `01-reading-an-entry` and `02-reading-two-entries`); `@cueline/e2e`'s tests describe the first case
through Playwright Test and Cypress.

## 1.0.3

- **`"lexiconFiles"` shares one pronunciation dictionary between projects.** A list of files in the
  shape of `"lexicon"` (`~/` is the user's profile folder, environment variables are expanded, a relative
  path starts at the project); later files override earlier ones and the project's own `"lexicon"`
  overrides them all. A missing or invalid file stops the run, naming the path as written and in full.

- **`cueline init --target desktop` adds Cueline to a test project you already have.** In an xUnit or
  NUnit project built for Windows (`net10.0-windows`) it adds `Cueline.Desktop.XUnit` or
  `Cueline.Desktop.NUnit` alone — no Playwright, no Selenium — after the same switch from xUnit v2 or
  NUnit 3 the web setup offers, plus `cueline.json`, `.cueline/` and the calculator story and window in
  `Films/`, in the project's namespace. At a keyboard, a project built for Windows is asked what it
  films; the desktop asks for the program to start, not the browser library. MSTest, `--driver` and a
  project not built for Windows are refused with the reason and nothing changed; `--dry-run` shows the
  plan. "Next" suggests `cueline install ffmpeg` and the render command. Until now the run was refused.
- **`cueline render --frames-only` photographs a desktop story.** Until now it was refused. The story is
  drawn as for a film — covers, backdrop, light, click ring — with the frame guard watching and nothing
  recorded, and leaves the browser's `stills.json` and `stills/` (the control the step touched cut out
  beside each picture). A window of another program over the picture stops the run and deletes its
  pictures. New: `DesktopOptions.FramesFolder`, `DesktopSession.TakeStillAsync`, `DesktopSession.Photographing`.
- **`InsetSource.Element(() => element)` on a desktop.** `Cueline.Desktop` photographs a control for an
  inset, or a region with a control inside it boxed (`InsetSource.Element(() => region, highlight: () =>
  element)`), as the browser packages do, from the screen with the covers on (`DesktopInsets`).
- **Episodes on a desktop.** `DesktopTest` (xUnit and NUnit) has `Episode<TStory>()` and `IsEpisode`,
  `DesktopRun` has `PlayOn` and `IsEpisode`: another story's steps played on this story's application.
  The episode's own `Options`, `Launch` included, are ignored.
- **`failure.json` of a desktop story has its picture.** A step that fails on a run `cueline` asked for
  leaves `failure.png` of the recorded rectangle, with the covers on — which a measuring run now starts
  too. No picture when the application's window no longer fills it or another program's window is
  over it, whatever the frame guard is set to.
- **Playwright films are recorded losslessly.** A Playwright take is recorded from Chromium's own
  screencast, at full quality and the page's own size, into a lossless Matroska file (`take-<n>-….mkv`,
  libx264 crf 0, 4:4:4) by ffmpeg — the recorder Selenium films already used, now shared. Playwright's
  built-in recorder encoded VP8 at a low fixed bitrate, and boards' dark gradients came out banded and
  blocky before the cut ever saw them. Without ffmpeg on the PATH (`SessionOptions.Ffmpeg`) a take falls
  back to Playwright's recorder and says so. Selenium's screencast frames are now asked for at JPEG
  quality 100 instead of 90. The TypeScript `@cueline/e2e` package still records with Playwright's video.
- **The cut encodes at higher quality by default.** `encoding.crf` is now 16 (was 18) and
  `encoding.preset` `slow` (was `medium`); with `libx264` the cut also passes `-x264-params aq-mode=3`,
  which keeps dark gradients from banding, unless `encoding.args` tune x264 themselves (`-x264-params`,
  `-x264opts`, `-aq-mode`). A hardware encoder still takes `"crf": null`. Films take longer to encode
  and are somewhat larger.
- **A Selenium project's cut no longer needs Playwright's browsers.** The cut photographs cards and films
  HTML clips with Playwright's Chromium; where it was never downloaded — a project on Selenium, whose
  browser Selenium Manager finds — it now uses the Chrome or Edge installed on the machine, headless. Until
  now the first render with a clip stopped on Playwright's "run playwright install" message.
- **Dark boards stay smooth.** The cut encodes at `crf` 10 (was 16) with x264 tuned for dark, flat areas
  (`aq-mode=3:aq-strength=1.3:deblock=-2,-2:psy-rd=1.0,0.25`), so the browser's dithered gradients
  reach the film as they were recorded instead of in bands and blocks; a fullStory board measured SSIM
  0.9984 before and 0.9994 after against the lossless recording. HTML clips and agendas are filmed
  lossless, so the film is encoded once. Films are about three times larger. A project that sets its
  own `encoding.crf` or `-x264-params` keeps them.
- **Every film starts on black.** The first frame is black and the picture comes up out of it in 0.3 s,
  laid over the opening, so subtitles, chapters and sound keep their times. The cover carried inside
  the file is black too, at the film's size; `<film>.poster.png` beside it is still the chosen frame.
  A player that shows the first frame or the cover at a low resolution while the film loads showed a
  pixelated, frozen picture.
- **Typing is 20% faster.** `Tempo.Human` types at 37 ms a character (was 45), and so does the
  TypeScript `HUMAN` tempo. The sample series' Visual Studio typing plays back at 4.44x (was 3.7x).

## 1.0.2

- **Title cards and other cards work on macOS and Linux.** The `cueline` tool package carried
  Playwright's driver for Windows alone, because the packages are packed on Windows and Playwright
  copies only the driver of the machine that builds. On a Mac or Linux `cueline render` and `cueline cut`
  then failed at the first card with "Driver not found: …/node/darwin-arm64/node". The package now
  carries the driver of every platform (macOS arm64 and x64, Linux arm64 and x64, Windows x64).

## 1.0.1

- **A step shows as its sentence starts; a click still lands as it ends.** Once a render had measured
  the narration and the actions, every step waited before acting so that its action ended with its
  sentence — right for "click Add", wrong for a board turning to its next scene, a reveal or a page
  shown, which were then narrated before they appeared (11 s late on average in one board film). Now
  the wait is spent at the step's first click, typing or filling through the camera, so whatever the
  step shows before that is on screen as the sentence starts, and a step that never moves the pointer
  acts at once. `"look": { "timing": "auto" }` is the default; `"show-first"` and `"act-last"` time a
  whole film, line or variant one way, and `Step.ActFirst()` / `Step.ActLast()` (TypeScript:
  `actFirst()` / `actLast()`) one step. `.Fleeting()` is unchanged. Re-render a film to retime it; its
  narration comes from the cache.
- **`cueline render` warns about a long sentence over one picture.** A step narrated for more than 15 s
  without a word mark (`[[at:…]]`) is named, with how to split it.
- **Selenium does what Playwright does.** `Cueline.Selenium` covers data — `.Redact(() => By…)`,
  `Redaction.Selector`, `Redaction.Text`, `Redaction.Rectangle` and the project's `look.redact`
  (`SeleniumOptions.Redact`) — with the Playwright package's own `redact.js`, so the film, the stills,
  the insets and `failure.png` show the cover and `redactions.json` counts the places; on Chromium the
  covers are in every document from its first frame. `InsetSource.Element(() => by)` and
  `InsetSource.Element(() => region, highlight: () => by)` photograph an element for an inset as
  Playwright does (an `IWebElement` works too). `SeleniumTest` has `Episode<TStory>()` and
  `IsEpisode`, `SeleniumRun` has `PlayOn`. A step that fails on a run `cueline` asked for leaves
  `failure.json` and `failure.png` in the Playwright format, its `locator` the `By` as Selenium writes
  it, so `cueline` and the MCP server read a Selenium failure like any other. New in `Cueline`:
  `InsetSource.CaptureOn`, a capture handed the scene the story plays on.
- **`failure.png` of a measuring run is covered.** A step that failed while `cueline render` measured
  the story left a picture without the covers of `look.redact` and `.Redact(…)`, on Playwright too.
- **The control's picture in a Selenium guide** is of the control on a scrolled page as well; it was cut
  from as far up the page as the page was scrolled.
- **`cueline init --driver selenium`.** A web project can be made on Selenium WebDriver instead of
  Playwright (`--driver playwright`, the default): it references `Cueline.Selenium.XUnit` alone, no
  Playwright, and its example story is the same story on `SeleniumTest` with a `SeleniumPageObject`
  finding things with `By`. `cueline.json` does not change. Adding Cueline to an existing test
  project at a keyboard asks `Which library drives the browser? [playwright]` first (after the
  framework switch, when there is one); `--driver` answers it. Selenium has an adapter for xUnit v3
  only, so NUnit and MSTest with Selenium are refused with that reason, before anything is written. An
  older `Selenium.WebDriver` of the project's own is raised to the one Cueline is built on. In a
  Selenium project `cueline install browsers` installs nothing and says why (Selenium Manager fetches the
  driver on the first run), and `cueline doctor`'s browser line says whether Chrome is installed instead
  of checking for Playwright's Chromium.
- **`cueline install piper` warns about Lessac.** A voice whose model card names Lessac (the suggested
  Polish, German, French and Spanish ones do) is installed with a warning: the Lessac dataset is licensed
  for research only, with the address of the licence and what to use for commercial films instead.
- **Guide appendix.** Hand-written Markdown in `.cueline/assets/guides/<slug>.<language>.md` (or
  `<slug>.md` for every language; the folder follows `paths.assets`) is added to the end of `guide.md`,
  `guide.html` and every `--export` page on each render and in `--frames-only`, so material beyond the
  steps survives the next render. `guide.html` shows its headings, paragraphs, lists, code, emphasis,
  links and pictures as markup and everything else as text; with no file the guide is unchanged.
- **`cueline init` writes current test packages.** New and converted projects get Microsoft.NET.Test.Sdk
  18.13.0, MSTest 4.5.3 (MSTest.TestFramework and MSTest.TestAdapter) and `xunit.v3.mtp-off` 4.0.4
  (was 18.11.0, 4.5.2 and 4.0.2); `xunit 2.x` is now moved to `xunit.v3.mtp-off` 4.0.4.
- **Breaking: the packages are renamed.** The Playwright driver, the package `Cueline`, is now
  **`Cueline.Playwright`** (`src/Cueline.Playwright`), with the namespace `Cueline.Playwright` for its
  types (`PageObject`, `IStage`, `StoryRun`, `SessionOptions`, `Session`, `Stage`, `Look`, `Slate` and the
  rest), like `Cueline.Selenium` and `Cueline.Desktop`. `Cueline.Core`, the stories, steps and camera
  contract every driver shares, is now **`Cueline`** (`src/Cueline`); its namespaces `Cueline` and
  `Cueline.Artifacts` do not change. To migrate, replace the `PackageReference` to `Cueline` with one to
  `Cueline.Playwright` and add `using Cueline.Playwright;` to the files that use the types above.
  `cueline init` writes the new package and `using`.
- **`cueline` from npm: `@cueline/cli`.** A TypeScript project installs the command with its stories'
  package — `npm i -D @cueline/cli @cueline/e2e`, then `npx cueline init`, `npx cueline doctor`, `npx
  cueline render …` — and needs no .NET. `@cueline/cli` is a launcher with no dependencies; the standalone
  program (the one on each GitHub Release, Playwright driver beside it) is in `@cueline/cli-win32-x64`,
  `-linux-x64`, `-darwin-arm64` and `-darwin-x64`, optional dependencies npm installs only on their own
  platform. Nothing is downloaded at install or run time; arguments, stdin, stdout and the exit code pass
  through, and a platform package npm left out is named with the command that installs it. Run through
  npx, `init`'s `Next` and `doctor`'s fixes say `npx cueline …`. Every npm package of a release (with
  `@cueline/e2e`) carries Cueline's version. `tools/release/pack-npm.ps1` packs them into `artifacts/npm/`;
  nothing is published to npm yet. The standalone program on the GitHub Release stays the other way.
- **A failed step's report from `@cueline/e2e`.** A measured, filmed or frames-only Playwright Test run
  that stops on a step writes the .NET SDK's `failure.json` (step number and place, cue per language,
  error, the locator it waited for, the project's own source lines) and `failure.png` into `CUELINE_OUT`,
  and removes the last run's when it starts; the error still reaches Playwright Test unchanged. `cueline
  mcp`'s `render` and `read_report` hand it to an agent as the same structured `failure` a .NET story
  gives. `cueline render` now names where a story stopped in its error (`Step 2 failed: … Waiting for: …
  At: … Screenshot: …`), for .NET and TypeScript alike, and clears an earlier run's `failure.json` before
  it plays. Cypress does not write it yet. The TypeScript page (`docs/typescript`) now covers `init`,
  `doctor`, covering data, the commands that read the stories, `cueline mcp` and the failure report.
- **`cueline mcp`, `lexicon check`, `whats-new` and `install browsers` for TypeScript.** In a project
  whose stories are played through `"test.command"` (npm, Playwright Test and `@cueline/e2e`) none of them
  asks for an assembly any more. The MCP server lists, reads and renders the stories through the tests
  (`list_stories` and `read_story` from a listing run and a describing run per story, `render` as
  `cueline render <slug>` with nothing to build), finds a story's source by the name it gives `story(...)`
  or its `slug:`, lists page objects handed the `Stage` or the `Camera`, and hands the agent the TypeScript
  house rules, `write_story` prompt and page. `cueline lexicon check [slug]` and `cueline whats-new <version>`
  read the cues, chapters and release marks (`{ since: '2.4' }`, `.since('2.4')`) from the `steps.json` the
  tests write; `cueline stories --json` lists such a project too. `cueline install browsers` downloads the
  Chromium build the project's own Playwright, in `node_modules`, was made for — what `npx playwright install
  chromium` does — and never asks for `dotnet build`. .NET projects are unchanged.
- **Covering data in `@cueline/e2e` on Playwright Test.** `.redact(() => locator)`, `Redaction.selector`,
  `Redaction.text` (presets `email`, `token`, `iban`, `card`, or a regular expression) and
  `Redaction.rectangle` on a step, and `look.redact` in `cueline.json`, cover data in the page before
  anything is recorded, with the .NET package's own `redact.js` — the same covers, rules, presets and
  refusals as `.Redact` in .NET. A filmed or frames-only run writes `redactions.json`, which `cueline
  render` reports. Cypress cannot cover yet: a filmed or frames-only Cypress run of a story that asks to
  cover anything now stops instead of filming what it was asked to hide.
- **`cueline init` and `cueline doctor` for TypeScript.** In an npm project whose `package.json` names
  `@playwright/test`, `cueline init` adds Cueline beside the tests instead of writing a .NET project:
  `cueline.json` with `"test": { "command": "npx playwright test" }`, `.cueline/`, and an example story in
  TypeScript on `@cueline/e2e`, where `playwright.config` looks for tests. It asks the same questions as
  for an existing .NET test project, takes the same flags, and leaves `package.json` alone. `cueline
  doctor` there checks Node.js, `"test.command"`, `@playwright/test` and `@cueline/e2e` in `node_modules`,
  and the browser the installed Playwright drives — fixed with `npx playwright install chromium`, never
  `dotnet build`. .NET projects are unchanged.
- **Your folders stay off a filmed terminal.** On screen, `cueline` shows a path inside your profile
  as `%LOCALAPPDATA%\…`, `%APPDATA%\…` or `%USERPROFILE%\…` instead of `C:\Users\<name>\…` — the real
  profile too when a recording has moved `USERPROFILE` elsewhere. Output into a pipe or a file keeps the
  full paths.
- **`cueline scan` finds a user folder.** A path into someone's own folder (`C:\Users\<name>\…`,
  `/home/<name>/…`) in a film is reported as a `user folder`, with the name masked like every finding.
- **Typing on camera is a third faster.** `Tempo.Human` (and `HUMAN` in `@cueline/e2e`) waits 45 ms
  between keystrokes instead of 60. A story that sets its own `TypingDelayMs` keeps it.
- **An end slate can dissolve over the film.** `look.closing.card.fadeMs` (and `look.outro.fadeMs`) brings
  the end slate up over the film's last frame instead of cutting to it. The dissolve is part of the slate's
  own seconds, so nothing in the film moves and its length stays the same; `0` (the default) cuts straight
  to the slate as before.
- **Fixed:** a desktop story that starts a program of its own — a browser it opens to show something
  beside the application — was stopped by the frame guard as soon as that program's window showed. A
  window of any process the story's own process started now belongs to the film, like Cueline's own.
  A process younger than the guard's last look at the process list is looked up at once, so such a
  window is known for the story's from its first frame.
- **Packages:** every package carries the Cueline icon and a README of its own, which nuget.org shows as
  the package's page; `cueline.exe` of the standalone program has the icon too.
- **Docs:** `docs/THIRD-PARTY-NOTICES.md` names the licence of the dataset most suggested Piper voices
  were fine-tuned from (Lessac, research use only); the README says who starts an MCP prompt.
- **Licence:** the repository has a `LICENSE` file (MIT, Maybe Solutions), and every standalone
  program archive carries it as `LICENSE.txt`, with `THIRD-PARTY-NOTICES.md`, beside the program.
  The npm packages carry `LICENSE` too. The README has a disclaimer, `docs/CONTRIBUTING.md` says
  contributions are under the same licence, and `.github/` has a code of conduct and a security policy.

## 1.0.0

- **Cueline is released.** 1.0.0 is the first stable version: `dotnet tool install -g Cueline.Cli` finds it
  without `--prerelease`, and `cueline init` writes `Cueline 1.0.0` into the project.

- **A story run through `dotnet test` names the browser to install.** When the Chromium build Playwright
  expects is missing, `Session` says what `cueline render` says: "Playwright 1.65.1 drives Chromium 1255, which
  is not installed — run: cueline install browsers", followed by Playwright's own first line. Still a
  `PlaywrightException`, with Playwright's exception as its inner one; nothing is downloaded.

- **The index shows the day each film was made**, opposite its length on the card, in the page's language.
  The cut writes it into the manifest (`"made"`); a manifest from before takes the day of the oldest file
  the cut left beside the film.

- **Fixed:** `cueline poster` gave a finished film its cover, but the film's `.film.json` did not name it,
  so the index went on without the thumbnail. The cover is now written into the manifest, and the
  project's index is made again when `cueline.json` asks for one.

### New: a clip that is heard

- **`Step.Clip(file, seconds, sound: true)`** plays the clip's own sound where its picture plays, mixed
  with the narration; `look.music` goes down under it as it does under the narrator. A clip step with no
  narration lets the clip speak for itself, so one film can play another, finished film in full.
  `steps.json` carries `"clipSound": true` (absent otherwise; contract schema updated). A page (`.html`)
  is filmed without sound, so `sound: true` on one is refused when the story is written, and a video
  without sound is refused when the film is cut.
- **Fixed:** `"agenda": null` in a variant (or a line, or `[CuelineSetting]`) for a story with `Step.Agenda()` ended the cut with a NullReferenceException; it now stops with a message naming the step and what to change.
- **`{lang}` in a clip's name** is the language being cut (`Step.Clip("{root}/tutorial-{lang}.mp4")`): a film
  made in every language plays the clip of its own language. Videos only; a missing file names the language.
  The same holds for an inset from a file (`InsetSource.Video("{root}/clips/moment-{lang}.mp4")`).

## 0.3.0-preview.7 (2026-11-19)

- **Upgrade:** after moving from 0.3.0-preview.6, run `cueline install browsers` once (Playwright 1.65.1 drives
  Chromium build 1255). Until then `cueline render` stops before recording and `cueline doctor` reports it,
  both naming that command.
- **Playwright 1.65.1.** `Cueline` brings Microsoft.Playwright 1.65.1 (was 1.64.1), so its Chromium build
  changes: run `cueline install browsers` (or the project's `playwright.ps1 install chromium`) once after
  updating. Selenium.WebDriver 4.53.0 (was 4.52.0) in `Cueline.Selenium`.
- The adapters' floors stay as they were (NUnit 4.0.0, MSTest.TestFramework 4.0.0,
  xunit.v3.extensibility.core 3.0.0); repository-only: the test projects here use Microsoft.NET.Test.Sdk
  18.12.0, MSTest 4.5.3 and xunit.v3.mtp-off 4.0.3.
- **The `cueline` tool is packed by any solution pack**, not only one with `--no-build`: the Windows OCR
  it carries no longer breaks `dotnet pack Cueline.slnx` (NETSDK1005). The packages are the same.
- Repository only, nothing the packages do differently: package versions in `Directory.Packages.props`,
  the shared `.editorconfig`, every tag gets a GitHub Release with its notes from this file, publishing
  keeps its credentials out of the repository, the site is built only when `docs/` changes, examples in
  `docs/examples/`, `CONTRIBUTING.md` and `THIRD-PARTY-NOTICES.md` in `docs/`, film projects in `test/Ui/` (the README the `cueline` MCP server hands out follows the new paths).

## 0.3.0-preview.6 (2026-11-18)

- **`cueline` says why a story failed.** When an error has a cause ("the story failed while being read"),
  every cause underneath is printed too, one line each: `because <type>: <message>`.
- Repository only, nothing in the packages: `verify.ps1` before every pull request, CI on a manual
  start and once a month, the conformance cases moved to `test/conformance/`, the examples' speech
  key store has its own name.

## 0.3.0-preview.5 and earlier

### New: the watermark's own look, and folders on the index page

- **`look.watermark.position`** takes nine places: `top-left`, `top-center`, `top-right`, `middle-left`,
  `center`, `middle-right`, `bottom-left`, `bottom-center`, `bottom-right`. A mark that says something
  lines its text up to the same side. An unknown name stops the cut.
- **`look.watermark.background`** (a CSS colour, or `"none"`) and **`look.watermark.font`**
  (`family`, `sizePx`, `color`, `weight`) for a mark that says something; whatever is left out comes from
  the brand or stays as before.
- **`look.watermark.dodge`**: the mark steps aside, for one step, while that step's target lies under it.
- All of it per line, per story (`[CuelineSetting]`) and per variant, like the rest of `look.watermark`.
- **`index.show.folders`**: an "Open folder" link beside every film and every folder of `index.extra`.
- **`DesktopOptions.Companions`**: programs whose windows belong to the application although it did
  not start them (Visual Studio's `ServiceHub.ThreadedWaitDialog`); the frame guard lets them be.

### New: the outline highlight's own frame

- **`look.outline`** (`color`, `widthPx`, `holdMs`, `fadeMs`) sets the frame `"highlight": "outline"`
  draws, in Playwright, Selenium, desktop runs and `@cueline/e2e`. Left out, the frame is today's (red,
  3 px, 1100 ms, 380 ms); the colour follows `brand.colors.accent` when one is declared, like the click
  ring. Read while recording: per line and per story (`[CuelineSetting("look.outline.holdMs", "2000")]`),
  not per variant. A bad colour or a number out of range stops the run and names the key.

### New: many films in one command — a queue

- **`cueline render <assembly> <slug> <slug>…`** and **`cueline render <assembly> --all`** (and both
  without an assembly, for stories played through `"test.command"`) make the films one after another,
  each with its own result. Order: as named; with `--all`, by line (no line first, then by name), then
  `Order` (the stories without one last), then slug. Every name is checked before anything is said,
  and what `doctor` would say is missing is checked once for the whole queue. Every render option
  applies to every film; `--renew-index` writes the index once, at the end.
- **A film that fails does not stop the queue**, unless **`--stop-on-error`**: no further film starts
  and the rest are listed as skipped.
- **`--timeout <minutes>`** per film (none by default). A film over its time is failed and its test
  run is ended with every process it started (the application under test included). Narration and the
  cut are not interrupted half-way.
- **`.cueline/cache/STOP`**: looked for between films; the queue stops cleanly after the film being
  made, lists the rest as skipped, and removes the file. A `STOP` from before the queue started is
  removed at the start, and said so.
- **Summary** at the end — every film `ok`, `FAILED` or `skipped`, with its duration and the reason in
  one line — also written to `.cueline/cache/queue.json` (the last queue). Exit code 1 when any film
  failed.
- **`cueline describe`** gives every story `"lastRender": { "at", "ok", "reason", "seconds" }` (or
  `null`), from `last-render.json` in its working folder, written by queues and single renders alike
  (never by a render refused before anything ran). One `cueline render <assembly> <slug>` without the
  queue's options behaves exactly as before.

### New: a queue with `--isolated` records in one Windows Sandbox

- The narration of every film is said first, here; then **one Sandbox** is started and set up once
  (tools, fonts, `"sandbox.env"`, installers, the tests copied in) and records every film in turn;
  then each recorded film is cut here, after the Sandbox is done (cutting beside a live recording
  would cost it frames).
- The bootstrap protocol gains a result per story: `.cueline/cache/sandbox/stories/<slug>.started`
  and `<slug>.json`, read by the host as they come; a `stop` file the host writes when it sees the
  cache's `STOP` ends the queue before the next story. Each queued story's working folder is shared on
  its own; the work folder as a whole is not.
- Time: the setup has `"sandbox.timeoutMinutes"`; each film has `--timeout`, or
  `"sandbox.timeoutMinutes"` without it. A film over its time closes the Sandbox and is failed, and
  the films not reached get a new Sandbox (with `wsb`; without it they are failed with why).
- **`"sandbox.betweenStories"`**: a `.ps1` run inside between two films of a queue, to close what a
  story's own teardown leaves open. A failure is a warning. Project-wide.
- A queue's Sandbox uses the project's `"sandbox"` settings; a story whose line or settings change
  them gets a warning.

### New: the display's scale is checked for desktop stories

- `cueline doctor` prints the primary display's scale (`scale  ...`). For a project that films a
  desktop application and records on this desktop, a scale other than 100 % is named as a
  **problem** with its fix — set the display to 100 %, or record with `--isolated`. The film keeps
  the capture's size in pixels at any scale; what the scale changes is how large the application
  draws itself inside it. `cueline render` of a desktop story prints it as a warning before anything
  is said or recorded, and records as before.
- New key `"desktop": { "requireScale100": true }` (project-wide): the render refuses to start at a
  scale other than 100 %, and doctor counts it among the things to sort out (exit code 1). Not
  checked for `--isolated` / `"isolation": "sandbox"` (the Sandbox has its own desktop) or for
  browser stories; an unknown scale stops nothing.

### Fixed: desktop stories with WPF or UI Automation types are listed

- `cueline describe`, `stories`, `render` and every command that reads a story assembly built for
  `net10.0-windows` (its `runtimeconfig.json` names `Microsoft.WindowsDesktop.App`) now read it with
  the desktop runtime's assemblies from the .NET installation the tool runs on
  (`shared\Microsoft.WindowsDesktop.App\<newest of the same major>`). Before, a story class with a
  `WindowsBase` or `UIAutomationClient` type in its signature failed to load ("some types could not be
  loaded") and was missing from the list. The tool's own runtime still wins for everything it has at
  the version asked for; its older `WindowsBase` facade gives way to WPF's.

### New: a desktop project's folders, fonts and environment in Windows Sandbox

A `cueline.json` that writes none of the keys below records in the Sandbox as before, except that the
lent .NET and `CUELINE_SANDBOX` are now set for the whole machine inside it.

- **`"sandbox.folders"`**: `[{ "host": "C:\\Data\\Source", "sandbox": null, "write": false }]` maps
  folders of this machine into the Sandbox — mapped, never copied — at the **same path** unless
  `"sandbox"` names another, read-only unless `"write": true`. `host` may be relative to the project.
  Refused before the narration: a host folder that is not there, a place inside that is not an
  absolute path on `C:` (the Sandbox's only drive), one that is or holds `C:\Cueline`, one below
  `C:\Windows` or `C:\Users`, `C:\Program Files`, `C:\Program Files (x86)` or `C:\ProgramData` itself
  (a folder below them is allowed), and two entries at one place or one inside the other.
- **Fonts of `"requires.fonts"`** are installed inside before anything runs: their files are found on
  this machine (font registry for every user and for you, your own font folder), copied into
  `.cueline/cache/sandbox/fonts/`, and the bootstrap copies them into `C:\Windows\Fonts` and `HKLM`
  (without administrator rights: the Sandbox user's own font folder and `HKCU`, with a warning), loads
  them into the session and sends `WM_FONTCHANGE`. Files in this machine's Windows font folder are
  never copied (the Sandbox has them), a font already there is left alone, and a font that cannot be
  installed — or one found without a `.ttf/.otf/.ttc/.otc` file — is a warning, never the end of a
  run. One the machine lacks is the usual check before the render.
- **`.reg` installers**, imported with `reg import` (no `args`), beside `.exe`, `.msi` and `.ps1`.
- **`"sandbox.env"`**: `{ "NAME": "value" }`, set for the whole machine inside the Sandbox and for the
  bootstrap, before the fonts and installers. Variables Cueline or Windows sets are refused: `PATH`,
  `DOTNET_ROOT`, `PLAYWRIGHT_BROWSERS_PATH`, `CUELINE_*`, `ComSpec`, `SystemRoot`, `windir`, `PSModulePath`.
- **Quoting**: values written into the bootstrap double the typographic quotes (‘ ’ ‚ ‛) too, which
  PowerShell reads as single quotes.
- **`CUELINE_SANDBOX=1`** for the whole machine inside the Sandbox (`ContractEnvironment.Sandbox`),
  so a story and the application it drives can tell where they run.
- **.NET for the application too**: the lent folder is the whole .NET installation (every runtime in
  `shared\`, `Microsoft.WindowsDesktop.App` included); `DOTNET_ROOT` and `PATH` now point at it for
  the whole machine, so an application the story starts by its own `.exe` finds its runtime.
- **Who installs**: `sandbox.log` starts by naming the account the bootstrap runs as and whether it
  is an administrator; setting `"sandbox.env"` without one stops with that said.
- `"sandbox.folders"` and `"sandbox.env"` are keys of the whole project (`ConfigKeys`, the analyzer's
  and the TypeScript key tables, the schema): a line or a story cannot change them.

### New: describe says whether a story's measurements are still good

- **`stories[].measure`** in `cueline describe --json`: `{ "exists", "path", "at", "stale", "reason" }`.
  `"stale"` is true exactly when the next render would play the story unfilmed again to measure it —
  never measured, nothing measured, or the story changed since. A project that prepares something
  costly before each run asks this instead of reading `actions.json` in the working folder.

### New: cueline.json as the one source of truth — layers, lines and a story's own settings

A `cueline.json` that writes none of the keys below reads, records and renders exactly as before.

- **Layers.** One film's settings are `cueline.json`, then its story's line, then the story's own
  settings, then the variant being cut. Each layer changes only what it names: objects are merged key
  by key, a list or a value replaces what was there, and an explicit `null` switches a setting off.
  `ProjectConfig.LoadFor(root, scope)` reads them; `ProjectConfig.Load(root)` is unchanged.
- **`"lines"`**: a name, then any keys of `cueline.json` that differ for that line's films, and
  `"default": true` on the line a story without a line belongs to. A story joins one with
  `[CuelineStory(Line = "name")]`. A line that does not exist, two lines marked default, or a key in a
  line that is one for the whole project (`paths.cache`, `cacheDirectory`, `secretsId`, `cache`,
  `lines`, `variants`, `project`, `requires`, `brand`, `index`) is an error; `meta` may differ per line.
- **`[CuelineSetting("dotted.key", "value")]`** on a story changes one setting for that story's films.
  The value is read the way the key is (number, `true`/`false`, JSON for an object or a list, text;
  `null` switches it off). An unknown key (with the one it most likely meant), a key of the whole
  project or line, and a key set twice stop the story before anything is said or recorded.
- **Both halves lay the same layers.** Playwright, Selenium and desktop runs read the story's line and
  settings (`ProjectRoot.ConfigFor`, `StoryReader.ScopeOf`), so capture size, `url`, `look.highlight`/
  `click`/`scroll`/`redact`, `desktop.frameGuard` and languages take effect from an IDE as under
  `cueline render`; `speak`, `--frames-only` and `--isolated` follow them too. `steps.json` and
  `stories.json` gain the optional `line` and `settings` (absent when a story says nothing, so existing
  files are byte for byte the same), and the cut reads them through `Workspace.ConfigFor`.
- **TypeScript** (`@cueline/e2e`): stories take `line` and `settings` and lay them by the same rules (a
  copy of the key table, held to the .NET one by a test). Cypress refuses a filmed story whose line or
  settings change `capture`.
- **A line moves what the film is dressed with too**: clips, music, opening and closing videos, insets
  and card pages are found with the story's own `paths` (`paths.assets` in a line).
- **For whoever builds on it**: `ConfigKeys` (every key, how far it reaches and whether the cut or the
  recording reads it), `ConfigLayers`, `FilmLines`, `StoryNumbering`, `FilmFiles`. Every key is in the
  schema.

### New: `paths.film` names the films, numbered by their place in the line

- **`"paths": { "films": "artifacts/filmy", "film": "{number}-{slug}-{lang}" }`** makes `cueline render`
  write `artifacts/filmy/15-company-settings-pl.mp4`, a whole line in one folder. Left out, it is
  `{slug}/{lang}/{slug}-{lang}`, where films have always gone.
- **`{number}` is the story's place in its line**, not its `Order`: the line's stories ordered by
  `Order` (ties by slug) are 1, 2, 3 …, two digits at least, each line counted on its own; no `Order`,
  no number. A .NET project's stories are always counted (reading them is cheap); a project whose tests
  list the stories pays the listing run only when the number is used — the name has `{number}`, a card
  shows `"number"` or its page has `{number}` — and once per command.
- **One story's films are never taken for another's.** `{number}` right after `{slug}` is refused (a
  slug may end in digits: `intro-2-en`); `{number}-{slug}-{lang}` is fine. A slug with a `.` is refused.
  A file or folder that is exactly another story's name is never cleared or found as this film's.
- **Films that share a folder keep apart.** Their guide and pictures are named after the film
  (`<film>.guide.md`, `.guide.html`, `<film>.frames/`); a film with a folder of its own keeps
  `guide.md` and `frames/`. A new cut takes away only that film's files — under an old number too —
  never a neighbour's. `cueline scan`, `whats-new`, `--frames-only` and the MCP server follow the pattern.

### New: `cueline describe` — what a project's scripts ask instead of reading Cueline's files

`cueline describe [<assembly>] --json [--story <slug>] [--lang <code>]` prints the resolved settings
(every default filled in, folders absolute, each line's own, `"project"` as written) and every story's
film: line, number, titles, meta, own settings, each step's chapter, narration, frames and start in
the cut film, and where its film, subtitles and variants are or will be, with whether each is there. A
story that names a line `cueline.json` does not have says so in its `"problems"`; the others are
described as always. Without an assembly it finds the project as `cueline mcp` does, or asks the tests
through the recording contract. `"project"` in `cueline.json` takes anything and is never read. Each
story's `"meta"` has its line's declared defaults filled in. `describe --json` and `stories --json`
write UTF-8 to a file or a pipe, whatever the console's code page.

### New: an opening and a closing video, and variants of a film

- **`look.opening` and `look.closing`**: `[opening video] → [opening card] → film → [closing card] →
  [closing video]`. A video (any format ffmpeg reads; a bare name is looked for in the assets folder)
  is encoded with the film in one pass; subtitles, chapters, agendas, insets, the poster's moment and
  the clapperboard check count it. `look.bumper` and `look.outro` keep working as the cards' older
  names; each of the four is switched off on its own with `null`.
- **`"variants"`** name what a different cut of the same recording changes — only what the cut reads
  (`look.opening`/`closing`/`bumper`/`outro`/`watermark`/`agenda`/`poster`/`inset`/`music`, `encoding`,
  `guide`, `subtitles`, `paths.films`, `paths.film`); anything else is an error naming the key.
  `cueline render --variant <name>` (and `cut --variant`) makes only the variant, `<film>-<variant>.mp4`
  beside the film with its own subtitles, chapters, poster and versions and no guide, from the
  recording there is. Cutting a variant again replaces all its own files, in any format; cutting the
  film again keeps its variants; a film under an old number goes with them. A variant's name takes no
  spaces and no `.`.

### New: the machine is checked before recording

- **`"requires": { "fonts": [...] }`**: `cueline doctor` says whether each font is installed where the
  film is recorded and cut (also for `--isolated`), and names every mistake in `"lines"`, `"variants"`
  and `"index.extra"` at once.
- **`cueline render` refuses to start, before anything is said or recorded**, when the film could not
  be made: ffmpeg or ffprobe missing (not for `--frames-only`), Playwright's Chromium missing, libass
  missing for vertical or square versions, a required font missing, or a mistake in `cueline.json` —
  all listed at once, each with its fix. A missing speech key is only a warning.

### New: the brand as the one source of style, and cards Cueline composes from it

- **`"brand"`** (name, logo, colours by role — background, surface, text, muted, accent — heading and
  body fonts, and a `css` of the project's own) styles the title card, the end slate, the agenda, the
  mark in the corner, `guide.html` and the index of films. A role left out is Cueline's own: a project
  without `"brand"` renders exactly as before, `guide.html` byte for byte.
- **One style sheet.** Every page gets Cueline's `brand.css` — the roles as `--cueline-*` variables and
  rules by body class (`cueline-card`, `cueline-agenda`, `cueline-guide`, `cueline-watermark`,
  `cueline-index`) — with the project's own `brand.css` linked last, never before a page's doctype.
- **Composed cards.** A card without `"page"`, in a project with a brand or a card that says what it
  shows, is composed: `"card": { "show": ["logo", "number", "title", "line", "text"], "text": { "en": "..." } }`.
  A project page gets `{number}`, `{line}`, `{text}` and `{slug}`, filled in one pass, so a title that
  reads `{slug}` stays a title.
- **Marks on the recording** take the declared roles unless `"look"` names a colour (click ring, inset
  box, frame and outline, the cover over data). The clapperboard stays magenta. `cueline doctor` hints
  at a font in `brand.fonts` that `requires.fonts` does not list.

### New: `cueline index`, the page of every film

- **`cueline index`** writes one self-contained HTML page of the project's films (`"index"`; left out,
  `index.html` in the films folder): a tab per line with **Films** and **Materials** (steps with
  picture, chapter and narration, subtitles, poster, variants, versions for feeds), the files
  `"index.extra"` names, title and intro per language, and a search that opens the film where the step
  starts. It works from `file://`, is styled with the `--cueline-*` variables and has
  `<body class="cueline-index">`. A line may change its tab's `title`, `intro`, `show` and `extra`.
- **The cut writes `<film>.film.json` beside every film** — story, language, line, its place in the
  line, title, meta, files and each step's start — and the index is made from those alone, found below
  the films folders but never in `node_modules`, `.git`, `bin`, `obj` or hidden folders. Films stand
  in the order of the numbers they show, so a story moved in its line and only cut again is listed where
  it now belongs.
- **The page is refreshed after every render and cut** when `cueline.json` has `"index"`;
  `--renew-index` writes it once without the key. A page that cannot be written is a warning: the film
  is made.

### New: meta declarations, checked while the project compiles

- **`"meta"` in `cueline.json`** declares what stories may say with `[CuelineMeta]`: per name `type`
  (`string`, `int`, `bool`), `required`, `default` and `values`; a line changes a declaration field by
  field. Defaults are filled in when a story is read, so `steps.json` carries them. Without `"meta"`,
  anything goes, as before.
- **A Roslyn analyzer**, shipped inside `Cueline.Core`, checks stories while they compile: CUE001
  required meta missing, CUE002 undeclared meta, CUE003 value not allowed, CUE004 wrong type, CUE005 a
  declaration that contradicts itself, CUE010 unknown `[CuelineSetting]` key or one a story may not set,
  CUE011 a value the setting cannot take, CUE020 unknown line, CUE021 two stories of one line with the
  same `Order` above 0 (where `Order` numbers the films: with `"lines"` or `{number}` in `paths.film`).
  `<CuelineAnalyzer>false</CuelineAnalyzer>` turns it off.
- **`cueline stories`** runs the same checks for stories the analyzer does not see and exits with 1 on
  a problem; **`cueline doctor`** reports CUE005. Reference: [docs/meta](docs/meta/README.md).

### Fixed: a declared title lost to the story's first chapter

A film's title was its first chapter even when the story declared one, so a story with
`[CuelineStory(Title = "Jak dodać klienta")]` that opened with the chapter "Przejście do listy
klientów" carried the chapter as its title. **Visible change:** films whose story declares `Title`
*and* opens with a chapter now carry the declared title on the title card, in `cueline describe`
(`titles`), in `steps.json`, in `<film>.film.json` and in the index, and under the end slate and the
guide. Chapters stay chapters. Stories that declare no title are unchanged.

- **`[CuelineTitle("pl", "...")]`** (new) gives one language its own title. The order is
  `[CuelineTitle]` for the language, `[CuelineStory(Title)]`, the first chapter in that language, the
  slug. Two titles in one language stop the story when it is read.
- A story that opens no chapter has its declared title in every language it speaks.
- **TypeScript** (`@cueline/e2e`): `{ title }` on a story wins over its first chapter the same way. A
  title per language is not in the TypeScript package yet.

### Fixed: `cueline lexicon show` and `voices --sample` showed a cache key without `"cacheAs"`

- The key shown is now the one a render uses, so clips kept through `"cacheAs"` no longer look as if
  they would be said and paid for again. A voice or rate named on the command line is keyed as its own
  clip.

### Fixed: `cueline init` asked for a Cueline version that does not exist

- **A project made by a preview tool restores again.** The tool took its version from the assembly
  version, which has no room for a prerelease part, so Cueline.Cli 0.2.0-preview.18 wrote `Cueline` and
  `Cueline.XUnit` 0.2.0 into the project, and restore stopped with NU1102 on a feed that holds only
  previews. The version now comes from the informational version (the package version, without the
  `+commit` the SDK adds), in one place: `cueline init` for a new project and for an existing one,
  `cueline --version`, and the version the MCP server gives. A build with no version given is 1.0.0, as
  before, so a local build and CI's packed feed keep restoring the way they did.

### Fixed: a film that opened on the magenta clapperboard

- **The clapperboard is found where it really comes down, past a stray frame in it.** Now and then
  Playwright's recorder writes a frame of the page from before the card in among the card's own
  frames. The search stopped at that frame, so the card seemed to come down seconds early, every
  step was lined up that much too soon, and the film opened on the rest of the card — caught by the
  check on the finished film as "frame(s) flashing magenta" and set aside, which is how it showed on
  CI (twice, on `finding-what-to-see` and `api-film`, then once in 120 renders made to catch it).
  The card now counts as down only once it stays down for a quarter of a second (the stray frame was
  40 ms); the colour coming back later still is not taken for it. This applies to every recorder.

### New: `cueline init` adds Cueline to a test project you already have

- **Run in the folder of an existing test project** (xUnit v2 or v3, NUnit, MSTest — found by its
  package references), or given `--project <csproj>`, `cueline init` adds Cueline to it instead of
  writing a new project, and says so in its first line. It asks only about the films (languages and
  voices, look, picture size, films folder, cache retention) and whether to add an example story, then
  shows every change and asks once more.
- **What it changes**: the `Cueline` and adapter package references at the tool's own version, beside
  the project's own and indented like them; `cueline.json` with `$schema`; `.cueline/` with its
  `.gitignore` for the cache; and, by default, `Films/HowToGetStarted.cs` and `Films/SearchPage.cs` in
  the project's namespace. The project file is edited as XML: comments, order, byte order mark and line
  endings stay. A file already there is kept, never overwritten.
- **Too old for the adapter**: the xUnit template of Visual Studio and `dotnet new` (SDK 10.0.102)
  still gives xUnit v2 (`xunit` 2.9.3), and `Cueline.XUnit` needs v3. Init explains this and offers the
  switch to `xunit.v3.mtp-off` 4.0.2 — the package a new project gets — with the exact line, default
  yes; NUnit 3 and MSTest 3 are offered NUnit 5 and MSTest 4 the same way. .NET older than 10, central
  package versions and v2-only packages are refused with what to do by hand.
- **A flag for every question**: `--engine`, `--voice [language=][engine:]voice`, `--click`, `--size`,
  `--films`, `--retention`, `--no-example`, `--no-switch`, and `--dry-run` to print the plan and change
  nothing. They work for a new project too.

### New: an element lit on a word, and subtitles word by word

- **Word times from the engines.** With `"wordTimings": true`, Azure says a paragraph through its batch
  synthesis REST API (`wordBoundaryEnabled`; the same SSML, voice and MP3, seconds to a couple of
  minutes in Azure's queue — a project without word timings keeps the quick real-time call), Google
  marks every word with `<mark>` and asks `v1beta1` for its timepoints, and ElevenLabs keeps using
  `/with-timestamps`. The times are cached with the clip, keyed like the audio. Where an engine cannot
  tell (Piper, a program, a Google paragraph over 5000 bytes, a clip made before), the times are
  estimated from the length of the words and written as `"wordsEstimated": true`; nothing is said again
  to get them.
- **An element lit on the word the narrator says about it.** A cue marks the word with
  `[[at:name|words]]` (`[[at:words]]` for a step's one word) and the step says what happens then with
  `.At("name", () => Camera.LightAsync(...))`. The bracket reads and sounds as its words, so the clip
  keeps its cache key. The moment goes into `voice.json` (`steps[].marks`, from the start of the step),
  and a filmed run does the action at it, beside the step's own; a run without narration does it
  first. Reading a story stops on a mark with no `.At`, an `.At` that a language does not mark, and a
  name marked twice. A film recorded once for several languages lights on the first language's word.
- **`ICamera.LightAsync`**: into view, its box written down, lit — no cursor, no click. On the locator,
  `AutomationElement`, `IWebElement` and `By` extensions, and as `LightAsync` in `PageObject`,
  `DesktopObject` and `SeleniumPageObject`. A default implementation (only marking) keeps an `ICamera`
  of your own compiling.
- **Word-by-word subtitles**: `"subtitles": { "wordByWord": true }` puts a WebVTT timestamp before
  every word of the `.vtt` file, with a `STYLE` block greying the words not yet said, and fills the
  subtitles burned into the vertical and square versions word by word. The `.srt` file stays as it
  was, and so does everything without the setting.
- **The recording contract**: `voice.json` gains the optional `steps[].marks` and
  `clips[].wordsEstimated`; `PlayOptions` gains `WordMarksMs`, read by `RunFiles.OptionsFor`.
- **For a project that already had `"wordTimings": true`**: new Azure and Google clips are now said
  through the timed paths above — Azure's batch queue is slower than the quick call, so a first render
  of many new sentences takes longer (clips already cached are not said again). The word times written
  into `voice.json` are now put in order and inside the clip (a last word timed past the end of the
  file ends where the file does).
- **One camera shot at a time per scene.** `Camera` now finishes a click, a point, a mark or a light
  before it starts the next, so a word's light never scrolls the page between a click's aim and its
  landing. A single story did one at a time anyway; nothing else changes.

### New: TypeScript — Playwright Test and Cypress, a GitHub Action, an Azure Pipelines template

- **`@cueline/e2e`** (`packages/e2e`, MIT, not on npm yet): the recording contract for TypeScript, one
  package with two entry points over one story model. `@cueline/e2e/playwright` registers a story as a
  Playwright test (`story(test, name, options, stage => steps)`); `@cueline/e2e/cypress` as a Cypress test,
  with `@cueline/e2e/cypress/plugin` in `setupNodeEvents`. The steps are the .NET SDK's — `Step.do`,
  `still`, `clip`, `agenda`, `offCamera`, and `cue`, `chapter`, `hold`, `closeUp`, `fleeting`, `when`,
  `inset`, `anchor`, `since` — with the same rules; a `camera` points, clicks, types and selects on
  camera (cursor, light, the box for the close-up and the guide). Describing, listing, measuring, filming
  (clapperboard, takes, cuts, marks, captured insets on Playwright) and frames-only runs; the cursor, light,
  clapperboard and filming notice are the .NET package's own scripts. A test stays a plain test when no
  `CUELINE_*` is set. Cypress films in Electron with `--no-runner-ui` (its own video, kept in time with the
  run); not yet on Cypress: a second take, insets photographed during the run. Not yet anywhere: covers.
- **Examples** (`examples/typescript`): the four Wikipedia films of the conformance cases on Playwright
  Test, and one story on a small app told on Playwright Test and on Cypress.
- **Conformance for TypeScript**: `packages/e2e/scripts/conformance.js` plays a project's stories through
  its `test.command` and compares their `steps.json` with frozen ones. The TypeScript Wikipedia stories read
  into `conformance/cases` byte for byte on Windows, Linux and macOS, and the Cypress story into its
  Playwright twin's (CI job `typescript`).
- **GitHub Action** `.github/actions/cueline`: the standalone `cueline` (a release, `latest`, or `source`),
  ffmpeg, the project's dependencies and Playwright browser, the speech cache, `cueline render` for the
  stories and languages asked for, and the films and the guide as two artifacts. CI films both TypeScript
  examples with it (job `typescript-film`).
- **Azure Pipelines template** `.azure-pipelines/cueline.yml`: the same as a steps template, publishing
  two pipeline artifacts. Not yet run anywhere. A template rather than a marketplace (VSIX) extension.

### New: Selenium WebDriver, and tests in any language

- **`Cueline.Selenium` and `Cueline.Selenium.XUnit`.** Stories on the official `Selenium.WebDriver`
  (4.52) with the same cursor, light, clapperboard, timeline and film as on Playwright, through the same
  `ICamera`: `SeleniumTest`, `SeleniumPageObject` (`By` in place of locators),
  `element.OnCamera(Camera)` / `By.Name("q").OnCamera(Camera)` and `camera.ClickAsync(By)`. The scripts
  that draw are the Playwright package's own files, linked. A film is recorded from the browser's own
  screencast (Chrome or Edge, headless) into ffmpeg; Selenium Manager fetches the driver. Not yet on
  Selenium: covers, insets taken from an element, episodes. Example:
  `examples/dotnet/wikipedia-selenium`.
- **The recording contract** (`docs/contract`, published at `/contract/`): the files between the tests
  and the renderer — `steps.json`, `voice.json`, `actions.json`, `timeline.json`, `stills.json`,
  `redactions.json`, `stories.json` — and every `CUELINE_*` variable, with a JSON Schema each. Contract
  version 0.1 is the `"cueline": "0.1"` every file already carried; no file changed.
- **`cueline render <slug>` without an assembly.** `"test": { "command", "cwd", "env" }` in
  `cueline.json` names the command that runs a project's tests in any language; render runs it once per
  run with `CUELINE_DESCRIBE`, `CUELINE_MEASURE`, `CUELINE_RECORD` or `CUELINE_FRAMES`, and the story and
  folders in `CUELINE_STORY`, `CUELINE_LANG`, `CUELINE_WORK`, `CUELINE_OUT` and `CUELINE_PROJECT`
  (`{story}` and `{lang}` are filled in on the command line). `cueline stories` without an assembly asks
  the tests for `stories.json`. A .NET story's test is now given the same variables; it reads only the
  ones it always did.
- **A standalone `cueline`.** Each release attaches `cueline-<version>-<rid>` archives for win-x64,
  linux-x64, osx-arm64 and osx-x64: one self-contained executable (not trimmed) with the Playwright
  driver beside it. Rendering through `test.command` needs no .NET at all; CI proves it on a machine
  with .NET removed (`examples/contract/minimal`, a story told by a Python script).
- **Conformance** also plays every case through a test command written in Python and requires the
  .NET path's plan, subtitles and guide byte for byte, and holds the Selenium story to its Playwright
  twin's `steps.json`. The JSON Schemas are checked against every case and every writer, field by field.

### Breaking changes

- **`Scroll` and `Scrolls` moved from `Cueline` to `Cueline.Core`**, keeping the namespace `Cueline`, so
  a Selenium story reads `look.scroll` without Playwright. Source compiles unchanged, and `Cueline`
  forwards the two types, so an assembly built against an older `Cueline` still finds them.

- **Desktop films are lit, and stop when another window comes over them.** `look.highlight` now
  applies to desktop stories too, so a desktop film that showed nothing around the clicked control
  now dims the rest of the picture (the default, `"dim"`); set `"look": { "highlight": "none" }` for
  the old look. And a desktop recording now fails by default when a window of another program
  appears over the picture (see "The frame guard" below); `"desktop": { "frameGuard": "warn" }` or
  `"off"` records as before. Browser films are unchanged.
- **`Highlight` and `Highlights` moved from `Cueline` to `Cueline.Core`**, keeping the namespace
  `Cueline`, so the desktop can read the same setting. Source that uses them compiles unchanged; a
  binary built against an older `Cueline` has to be rebuilt.
- **.NET 10.** Every package targets `net10.0` (`Cueline.Desktop` and its two adapters
  target `net10.0-windows`). A project on .NET 8 or 9 can no longer reference them.
- **The `cueline` tool needs the .NET 10 runtime.** It still rolls forward to any newer runtime
  on the machine, but no longer starts on .NET 8 or 9 alone.
- **Microsoft.Playwright 1.64.1.** `Cueline` now depends on Playwright 1.64.1 or newer, and each
  Playwright version comes with its own browser build. Run the install again after upgrading:
  `pwsh bin/Debug/net10.0/playwright.ps1 install chromium`. A project that pins
  `Microsoft.Playwright` 1.62.x directly has to raise it to 1.64.1, or restore fails with NU1605
  (package downgrade).
- **Cueline.MSTest requires MSTest 4.** MSTest 4 moved its attributes to another assembly and
  matches them by exact type. A base class built against MSTest 3 therefore has its
  `[TestMethod]` and `[TestInitialize]` silently ignored by a project on MSTest 4 (the compiler
  reports MSTEST0082), and the story never runs while the suite still reports success.
  `Cueline.MSTest` is built against MSTest 4.0.0, so a project on MSTest 3 has to move to MSTest 4.
- **One `.cueline` folder.** A story's working files (steps, voice, recording, timeline, title cards)
  moved from `obj/cueline/<slug>/` to `.cueline/cache/work/<slug>/`, beside `cueline.json`. Nothing
  needs migrating: the old folder can be deleted, and the next `cueline render` makes everything
  again (one measuring run per story; the speech comes from the cache). Ignore `.cueline/cache/` in
  git — `cueline init` writes `.cueline/.gitignore` for that. `cueline.json` stays where it was and
  still marks the project's root.
- **Upgrade the packages and the tool together.** The story's test (`Cueline`, `Cueline.Core` and
  the test-framework package) writes the working folder and the `cueline` tool reads it. A test on
  an older package writes to `obj/cueline/` while a new tool looks in `.cueline/cache/work/`, and the
  other way round, and the render stops with "There is no recording". Raise every `Cueline*` package
  and the `cueline` tool to the same version in one go.
- **Spoken clips are kept per project**, in `.cueline/cache/speech`, instead of in the machine-wide
  `~/.cueline/speech`. Nothing is paid twice: a clip found only in the old folder is copied into the
  project's cache the first time it is needed, and the old folder is never written to. A project with
  `cacheDirectory` set keeps using it, as before.
- **Engines are started in the project.** A relative path in an engine's `args` (a script, a model)
  is now relative to the folder `cueline.json` is in, not to the folder `cueline` was typed in, and
  so is a `command` given by a relative path. **A project whose engine calls a script by a path
  relative to the repository root has to change it** — for `cueline.json` two folders down,
  `"-File", "tools/Speak.ps1"` becomes `"-File", "{root}/../../tools/Speak.ps1"`, or the script moves
  to `.cueline/scripts` and is named as `{scripts}/Speak.ps1`. Absolute paths and bare command names
  behave as before.
- **`look.bumper.page` is read relative to the project**, as documented; it used to be read relative
  to the folder the command was typed in.
- **Temporary files** (a clip being spoken, the chapter list, a long filter graph) are made in
  `.cueline/cache/tmp` rather than the system's temporary folder.
- **`ProjectConfig.Load` throws `ProjectConfigException`** (still an `InvalidOperationException`) for
  a file that is not JSON, and the command line prints it as one sentence instead of as a crash.

### Not breaking

- **`cueline mcp`: stories written with an AI agent, not vibe coded.** A Model Context Protocol
  server over stdio for an agent in the editor (Claude Code: `claude mcp add cueline -- cueline mcp`,
  or `.mcp.json`; VS Code: `.vscode/mcp.json`). Tools: `list_stories`, `read_story`,
  `list_page_objects`, `render` (builds the test project, `framesOnly` by default, progress line by
  line), `read_guide`, `read_report`, `doctor`, `lexicon_check`, `voices`; resources with the house
  rules of a story, the README, the `cueline.json` schema and the project's own `cueline.json`; and a
  `write_story` prompt. The server edits no source file — the agent edits with its own tools, so every
  change goes to human review — reads nothing outside the project, its cache and its films folder,
  runs only this project, installs nothing, and runs every command in a child process with a time
  limit. The recording itself stays free of AI: repeatable, and no model looks for a selector while a
  story plays. New dependency of the tool: `ModelContextProtocol.Core` 2.4.0 (Apache-2.0).
- **Where a failed render stopped, as a file.** A `cueline render` whose story fails on a step writes
  `failure.json` (and `failure.png`, the page at that moment) beside the run's other files: the step's
  number and place in `Story()`, its cue in each language, the exception, the locator the step waited
  for, and the project's own source lines — ending with the line the step is written on, read from
  the debug symbols. Cleared when the next run starts; not written by a plain test run. The command
  line prints what it always printed, and the exception reaches the test framework unchanged.
- **`cueline stories <assembly> --json`** lists the stories as JSON: slug, class, title and chapters
  per language, languages, steps.
- **API documentation as a film: `examples/dotnet/api-film`.** One film shows `POST /api/clients`,
  the answer (`201 Created`, `Location`, the client with its id) and, at the same moment, the new
  client lit up on the application's list; then a call without an e-mail refused with `400` problem
  details and the list unchanged. The application is the example's own ASP.NET Core minimal API
  with one page, started in the test process by an xUnit assembly fixture on `127.0.0.1` and a free
  port, and the page hears of new clients by server-sent events. The API console is laid onto the
  application's unchanged page with `SessionOptions.InitScript`; each call is shown and sent with
  `HttpClient` from one value, and the story fails when an answer differs from the one documented.
  The API key is covered with `.Redact(Redaction.Selector("[data-secret]"))`. CI plays it on every
  push and renders it without speech, checking both films and that the key was covered. No change
  to the libraries.
- **Patterns in the documentation:** an onboarding film for a new developer
  ("how to run the project") and a film for an architecture decision
  (context, options, decision, consequences, with `docs/decisions/` as the worked source) — story
  skeletons, which features to use, keeping them fresh in CI, and pitfalls. Rendered as
  `docs/patterns/*.html` and linked from the site, with a new "API documentation as a film" section.

- **Recording in Windows Sandbox.** `cueline render <assembly> <slug> --isolated` (or
  `"isolation": "sandbox"` in `cueline.json`) measures and records the story inside Windows Sandbox,
  while the narration before it and the cut after it stay on this machine. Nothing of your own work
  (mail, Teams, a notification) can come into the frame, and your mouse stays yours. The test
  project's build is shared read-only and copied in, only the story's `work/<slug>` folder (where
  the recording lands, as always) and the staging folder are writable, the rest of the cache and
  the films folder are not shared, and the clipboard,
  microphone, camera and printers are switched off. .NET, ffmpeg and Playwright's browser are lent
  read-only from this machine instead of downloaded; `"sandbox": { "installers": [...] }` installs
  the application under test first. With the `wsb` command line (Windows 11 24H2+) Cueline starts,
  runs and stops the Sandbox itself; without it, `WindowsSandbox.exe` opens a generated `.wsb` whose
  logon command runs the recording and shuts the Sandbox down. Everything handed over is in
  `.cueline/cache/sandbox/`, with the Sandbox's log streamed into the render's output.
  `cueline doctor` gains an "isolated" section: the Windows edition, the
  `Containers-DisposableClientVM` feature (with the command to switch it on, which Cueline never
  runs), virtualization, and whether `wsb` is there. New keys: `isolation`, `sandbox.memoryInMB`,
  `sandbox.networking`, `sandbox.vGpu`, `sandbox.timeoutMinutes`, `sandbox.installers`.
- **The guide without a film.** `cueline render <assembly> <slug> --frames-only` writes only the
  written guide: the story is played once in the browser, each step is photographed as it settles
  (cursor, light and click ring drawn as in a film, the clicked control cropped beside it), and
  `guide.md`/`guide.html` are written from those stills. No narration, no measuring run, no
  recording, no ffmpeg and no speech engine — cheap enough to refresh the guide in CI on every
  commit. A film already in the folder is left as it is. Browser stories only; a desktop story says
  so and stops.
- **Guide exports for documentation sites.** `--export mkdocs|docusaurus|docfx` (a list, or
  repeated; on `render` and on `cut`) writes `guide.<site>.md` beside `guide.md`: front matter with
  the title (`id` for Docusaurus, `uid` for DocFX), a "generated" note as that site's admonition
  (`!!! note`, `:::note`, `> [!NOTE]`), pictures relative to the page (`./frames/…` for Docusaurus,
  whose MDX also gets braces and angle brackets escaped) and an `<a id="…"></a>` anchor before every
  step. An export not asked for is removed on the next render.
- **Stable step anchors.** A step's anchor is `<slug>-step-<n>` — the story's own step number, the
  same in every language and every render — or `<slug>-<name>` for a step named with
  `Step.Anchor("export-csv")`, which survives steps being inserted before it. `guide.html` carries it
  on every step (beside the old `id="step-<k>"`) and every export uses it, so a "?" button in the
  application can link straight to `guide.html#<anchor>`. Names are checked when the story is read
  (kebab case, unique, never `step-<n>`); `steps.json` gains `anchor` only for a named step.
  `guide.md` is unchanged.
- **A search box in `guide.html`.** It narrows the page to the steps holding every word typed,
  ignoring case and accents, hides chapters left empty, shows "3 / 12", and gives the page back when
  a link points at a hidden step. It is the input's own handler, so the page stays one file with no
  script block and nothing loaded from anywhere.
- **Redaction in the frame.** `.Redact(() => locator)`, `.Redact(Redaction.Selector(css))`,
  `.Redact(Redaction.Text("email"))` and `.Redact(Redaction.Rectangle(x, y, w, h))` on a step, and
  `"look": { "redact": { "selectors": [...], "patterns": ["email", "token"], "style": "box" | "blur",
  "color": "#111111" } }` for every film. Covered in the page itself before anything is recorded —
  an overlay measured again before every paint — so the film, the guide's stills and every inset
  show the cover and never hold the data. Selectors and patterns (presets `email`, `token`, `iban`,
  `card`, or a regular expression; matched in text and in field values) are covered in the frame
  they first appear in; an element found by a locator is found again every 40 ms, at every step and
  before every picture. A step's cover holds to the end of the story, across takes, and a part played
  off camera covers what it covers on camera. On a desktop, `Redaction.AutomationId(id)`,
  `.Redact(() => element)`, `Redaction.Rectangle` and `look.redact.automationIds` are covered by a
  click-through window over the picture (always a solid block); the frame guard ignores it. Off by
  default: a project that says nothing injects nothing. The render report says
  `redacted en  7 place(s) covered`, and warns when covering was asked for and nothing was found.
  A plain test run covers nothing, like it draws no cursor.
- **The free voice in one command: `cueline install piper`.** Downloads the ready-built program of
  Piper's last release (rhasspy/piper 2023.11.14-2, MIT, with espeak-ng under GPL-3.0-or-later) for
  Windows x64 and Linux x64/arm64, and the voices `cueline.json` names from rhasspy/piper-voices on
  Hugging Face, into one folder per user (`%LOCALAPPDATA%\cueline\piper`,
  `~/.local/share/cueline/piper`, `~/Library/Application Support/cueline/piper`, or
  `CUELINE_PIPER_HOME`). Every file is checked before it is used: the program archives against
  SHA-256 pinned in the code, the five suggested voices against SHA-256 pinned at one revision of the
  voice repository, any other voice against the hashes Hugging Face's API gives (LFS SHA-256, git
  SHA-1); HTTPS only; a file that does not match is deleted and nothing is installed. Each voice's
  licence is read from its model card, shown, and the card kept beside the model. `--voice <name>`
  installs one voice, `--list [lang]` lists them, `--dry-run` says what would be downloaded. No
  Python, no PATH to edit: the built-in `piper` engine (and a project's own `"piper"` engine whose
  command is still the bare `piper`) runs the installed program and reads a voice named like
  `en_US-ljspeech-high` from the installed voices; a `<voice>.onnx` in the project folder still wins.
  On macOS the release's programs lack their libraries, so it points at `pipx install piper-tts` and
  still downloads the voices. `cueline doctor` shows the installed program and each voice model, and
  `--fix` offers `cueline install piper` when either is missing. The "speech with piper" CI job now
  installs Piper this way. Licences: `THIRD-PARTY-NOTICES.md`.
- **`cueline scan`: read the finished film for secrets.** A step before publishing, after the frame
  guard and redaction: frames at every scene change and at least every 3 seconds are read with
  Windows' built-in OCR (`Windows.Media.Ocr`) and checked for e-mail addresses, JWT and bearer
  tokens, AWS, Azure, GitHub, Google and Slack keys, private keys, password labels, random-looking
  strings, card numbers (Luhn), IBANs (mod-97), PESEL and NIP (check digits). The report says
  `frame 00:42  visible e-mail address: ja…et (25 chars)` — never a value whole. `cueline scan
  <film.mp4 | slug> [--lang]` exits 1 when it finds something. New setting
  `"encoding": { "secretScan": { "mode": "off" | "warn" | "fail", "allow": [...] } }` (default
  `"off"`, in the schema) runs it after every render; `"fail"` sets the film aside as
  `<name>.rejected.mp4`. Addresses at example domains are always allowed. On Linux and macOS it says
  "OCR scan unavailable on this OS" and is not a failure; `cueline doctor` lists Windows' OCR
  languages. The OCR is a separate `Cueline.Ocr.Windows` assembly (`net10.0-windows10.0.19041.0`)
  carried in the tool's `ocr/` folder with the Windows SDK projection (about 25 MB more in the tool
  package) and loaded on Windows only.
- **Vertical and square versions for social media.** `"encoding": { "formats": ["vertical", "square"] }`
  in `cueline.json`, or `--formats vertical,square` on `cueline render` and `cueline cut` (it wins for
  that run; `--formats none` makes none), writes `<story>-<language>.vertical.mp4` (1080×1920 — Reels,
  Shorts, TikTok) and `<story>-<language>.square.mp4` (1080×1080 — LinkedIn) beside the film, made
  from the finished film. A camera follows what each step touched, worked out from the timeline's
  marks rather than from the picture: it sets off 500 ms before the step, ignores a target already in
  view, glides on a critically damped spring and jumps at cuts; the window is moved by `sendcmd`
  commands, one line per frame it moves. The title card, the end slate, clips and agendas are fitted
  whole over a blurred copy of themselves; an inset turns the camera to it when it fits in the window
  and is fitted whole when it does not. The subtitles are burned in — large, on a box, above the
  platforms' controls — which needs an ffmpeg with libass: `cueline doctor` checks it when a project
  asks for formats, and the render stops before encoding without it. Off by default; in the schema.
- **`<story>-<language>.srt` beside every film**: the subtitles as SubRip, which LinkedIn takes and
  WebVTT it refuses, cut into pieces of at most two lines of 42 characters. The `.vtt` is unchanged.

- **The frame guard for desktop recordings.** While a desktop take is recorded, Cueline watches the
  recorded picture (WinEvent hooks for windows shown, brought to the front or reordered, and a check
  every 100 ms). A window of another program that comes up over it — a Teams message, an Outlook
  reminder, a Windows notification, a program that jumps to the front — stops the run with
  `Window 'Microsoft Teams' (ms-teams.exe) appeared over the recording at 00:12`, deletes every
  recording of the run and writes no timeline, so nothing reaches a film. The application's own
  menus, tooltips and dialogs (from any of its processes, or ones it starts), the story's own
  windows, and windows nobody can see never count; off camera nothing counts until the camera is
  back. New setting `"desktop": { "frameGuard": "fail" | "warn" | "off" }` (default `"fail"`, in the
  schema); with `"warn"`, `timeline.json` gains `intrusions` per take and `cueline render` names
  every window, when it appeared and whether it fell in a step or in a stretch cut out of the film.
  `DesktopOptions.FrameGuard` sets it in code.
- **The light on the desktop.** `look.highlight` — `"dim"`, `"outline"`, `"none"` — now lights the
  control a desktop step touches, matching the browser: a click-through window over the picture
  draws the 45 % black sheet with a padded, rounded hole that fades and glides over 260 ms, or the
  red frame that holds and fades and goes on a click. Drawn only while filming, never off camera.
  `DesktopOptions.Highlight` sets it in code.
- **`cueline doctor` checks the desktop before a recording**: Do Not Disturb (on, off, or `unknown`
  when Windows does not say), programs known for notifications that are running, other screen
  recorders running (OBS, ShareX, Bandicam, Camtasia, Snagit, ScreenToGif, Loom, Xbox Game Bar),
  Game Bar's background recording, each display's size and scaling, and whether the picture fits on
  the primary display above the taskbar. Warnings only: the exit code and the list of things to sort out are as before.
- **Desktop tests on the real desktop**, in `test/Cueline.Desktop.Tests`: a real window of another
  program caught over the picture, the light measured on screen, and a filmed take stopped and
  deleted. Windows only; set `CUELINE_SHARED_DESKTOP` to skip them on a desktop somebody is using.
- **Pronunciation: a lexicon, brackets in cues, and each engine's own way of saying things.**
  `"lexicon"` in `cueline.json` maps, per language, a written word to how it is said — a string, or
  an entry with `say`, `ipa`, `spell`, `lang` and `forms`. Every cue is searched for its words with no
  marking: the longest entry wins (`MEPS-A` before `MEPS`), an ending in small letters is kept with or
  without a hyphen (`Zorbicu` is said *Zorbiku*), a capital after a hyphen is another name (read as
  written, with a warning), and case matters. Each engine gets each word its own way: Azure and Google
  SSML (`sub`, `phoneme`, `say-as`; `lang` only on Azure multilingual voices and not on Google Chirp 3
  HD), ElevenLabs replaced text with break tags and, on `eleven_flash_v2`, phoneme tags, and Piper and
  engines of your own replaced text. Cues may ask for `[[pause:300]]`, `[[em:word]]`, `[[spell:PDF]]`,
  `[[lang:en-US|Page Object]]`, `[[date:...]]`, `[[time:...]]`, `[[number:...]]`, `[[ordinal:...]]`,
  `[[digits:...]]`, `[[telephone:...]]`, `[[version:...]]`, `[[voice:role]]` (a voice from the new
  `"cast"`) and `[[style:name]]`. Subtitles, the guide and titles show what the story wrote, never a
  bracket. A render lists what a voice could not do, and a voice that refuses `<phoneme>`, `<lang>`
  or `<emphasis>` with HTTP 400 is asked once more with those words as text instead of stopping.
  ElevenLabs additionally keeps the lexicon as a pronunciation dictionary on the account
  (`cueline-<project>-<language>`, a new version only when the lexicon changes) and attaches it to
  every request; `"elevenlabs": { "dictionary": false }` turns that off. **No clip is said again**: the speech cache now
  keys the spoken form of a sentence, which for a sentence without lexicon words or brackets is its
  text exactly as before. New commands: `cueline lexicon show`, `cueline lexicon check`,
  `cueline lexicon pls` and `cueline voices --sample <lang> --text "..."`. `"wordTimings": true` keeps
  when each word is said (ElevenLabs) beside each clip and in `voice.json`. `ISpeechEngine` gains
  `CapabilitiesFor`, `Preview` and a `SpeakAsync(SpeechRequest)` overload, all with default
  implementations, so an engine of your own still compiles; `VoiceClip` gains an optional `Words`.
- **The camera: page objects without compulsion.** Cursor travel, highlight, the click ring and the
  marks a close-up, an inset and the guide are framed on now live in one `Camera` behind `ICamera`
  (in `Cueline.Core`), instead of only in `PageObject`'s protected helpers. A story has it as
  `Camera` next to `Stage` and `Page` in every test base class (xUnit, NUnit, MSTest and both
  desktop adapters), and as `Stage.Camera`, `StoryRun.Camera` and `DesktopRun.Camera`. Three ways to
  use it, one film: inherit `PageObject` / `DesktopObject` as before; take an `ICamera` in the
  constructor of a page object with a base class of its own and call `camera.ClickAsync(locator)`;
  or put one line on camera with `locator.OnCamera(camera).ClickAsync()`. The camera offers
  `ClickAsync`, `PointAtAsync`, `TypeAsync`, `FillAsync` (empties the field, then types one character
  at a time) and `MarkAsync` (writes the box down for a close-up without moving the cursor);
  `PageObject` and `DesktopObject` keep their three helpers. The same names work on UI Automation
  elements. Another driver plugs in by implementing `ICameraTarget`. Existing page
  objects and desktop objects need no change: `PageObject` and the `AutomationElement` extensions
  now call the camera, which makes the same calls to Playwright, the cursor and the look in the same
  order as before. **One name is new:** a story class that already has a member called `Camera` now
  hides the inherited one (warning CS0108), and a file that imports `Cueline` and another namespace
  with a `Camera` type has to say which it means. `IScene` gains a `Camera`
  member with a default implementation, so a scene or stage of your own still compiles.
- **An agenda slate, computed.** `Step.Agenda()` is a step that shows "What we will see": every
  chapter after it (`.Chapter(...)`), in the language being cut, with how long each lasts (`42 s`,
  `3 min`). Nobody writes the page and nothing is rendered twice: the lengths come from the film's
  plan, which knows them once the narration is measured and the recording made, and the slate is
  drawn after planning and before the one encode. It is otherwise a clip — numbered, narrated,
  lasting the longer of its seconds and its sentence. The titles never wrap: they sit in one column as
  wide as the longest title in that language, and a list too wide for the frame is made smaller
  instead. `"look": { "agenda": { "seconds": 6, "page": ..., "heading": { "pl": "Co zobaczymy" } } }`
  sets its default length, its page and its heading (English and Polish are built in). A story whose
  agenda has no chapter after it is refused when it is read. `steps.json` marks the step with
  `"agenda": true`; a story without one writes the same file as before.
- **"What's new" films.** `[CuelineStory(Since = "2.4")]` marks a story as new in a release, and
  `.Since("2.4")` on the step that opens a chapter marks that chapter. `cueline whats-new <assembly>
  2.4 [--lang en] [--render]` joins everything marked into
  `artifacts/films/whats-new-2.4/<lang>/whats-new-2.4-<lang>.mp4`: an agenda slate ("What's new in
  2.4", `look.agenda.whatsNew` per language) listing the parts with their lengths, each part cut out
  of its story's finished film (a whole story without its end slate, a chapter as the stretch it
  covers, found by the chapters inside the film; the end slate's length is read from the film,
  where the cut now writes it as the comment `cueline:trailMs=`), and the end slate — in one encode, with subtitles,
  chapters and `.chapters.txt`. `--render` renders the marked stories first. A `.Since` on a step that
  opens no chapter is refused when the story is read. `steps.json` carries `since` only where it is set.
- **Chapters for a YouTube description.** Beside every film with chapters, `<slug>-<lang>.chapters.txt`
  lists them one per line (`00:00 Intro`, `00:42 Installation`; `h:mm:ss` from an hour up), the same
  chapters the film carries inside its file. The render warns — and still writes the file — when
  YouTube would not show them: fewer than three, or one shorter than ten seconds.
- **Music under the narration.** `"look": { "music": { "file": "theme.mp3", "volume": 0.25,
  "duckTo": 0.06, "fadeMs": 400 } }` plays a track under the film that goes down while the narrator
  speaks and comes back in the pauses. Deterministic: the loudness is written as a function of time
  from the plan's sentences (ffmpeg's `volume` filter), not left to a compressor listening for
  speech, so the same film ducks the same way every time. Pauses too short for the music to come back
  in (under two fades and a second) keep it down. The track loops, fades in, and fades away over the
  last two seconds. Narration and music together pass a limiter at -0.5 dBFS, so a loud word over the
  music never clips. Off unless asked for; a film without it is cut exactly as before.
- **An end slate.** `"look": { "outro": { "seconds": 3, "text": { "en": "Made with Cueline" } } }`
  ends every film on a slate with that line, the film's title and the story it was made from (its
  slug), photographed per language like the title card; `page` takes a project's own HTML
  (`{text}`, `{title}`, `{slug}`, `{language}`). Off unless asked for. The plan counts it, so
  subtitles, chapters and the encode's length all include it.
- **A schema for `cueline.json`.** `docs/schema/cueline.schema.json` (JSON Schema draft-07) describes
  every key, its type, default and allowed values. It is published at
  `https://cueline.github.io/cueline/schema/cueline.schema.json`, embedded in the `cueline` tool
  and packed in it as `schema/cueline.schema.json`. `cueline init` now writes that address as
  `"$schema"`, so Visual Studio and VS Code suggest keys and values (speech engines, `highlight`,
  `scroll`, `slateCheck`, inset and watermark positions) and explain each key on hover; the voice's
  explanation names `cueline voices`. VS Code accepts the comments and trailing commas Cueline reads.
  Existing projects can add the `"$schema"` line by hand; Cueline ignores it. The examples carry it.
- **`cueline doctor` warns about unknown keys** in `cueline.json`, with their full path
  (`"look.higlight"`), because the file is read leniently and a misspelt key is otherwise ignored.
  A warning only: it does not change the exit code or the list of things to sort out.
- **Insets.** `.Inset(source, position, size, caption)` shows a small picture in a corner of the
  film for as long as its step lasts: a picture or a looped video from the assets folder (a plain
  string — a bare name is looked for in `paths.assets`), a picture of the living page taken during
  the run with the element boxed (`InsetSource.Element(() => locator)`,
  `InsetSource.Screen(() => page, highlight: …)`), or any PNG a function returns
  (`InsetSource.Capture`). Laid on by ffmpeg when the film is cut — border, soft shadow, fade — so
  the recording is untouched and the box is never filmed. Where it goes and how it looks default to
  the new `"look": { "inset": { ... } }` (`position`, `size`, `marginPx`, `border`, `borderPx`,
  `shadow`, `fadeMs`, `highlightColor`, `highlightPx`, `outline`, `outlinePx`, `dim`). A film with no inset is cut exactly as before.
- **Clips.** `Step.Clip("intro.webm")` plays a video full-frame in place of the screen with the step's
  narration over it, for the longer of the clip and its sentence (a short clip holds its last frame).
  An `.html` page is filmed first, frame by frame, with every CSS animation and the page's clock moved
  one frame at a time — so an animation an assistant wrote as HTML goes into a film as it is.
  `steps.json` carries `"kind": "clip"`, `clip` and `clipSeconds`; insets travel as `inset`, and a
  picture taken during the run is written beside `timeline.json` in `insets/`.
- **`guide.html`** is written beside `guide.md`: the same steps, words, screens and cropped controls,
  as one self-contained page that follows the reader's light or dark setting. `"guide": { "html": false }`
  turns it off; `guide.md` is always written.
- **`cueline render` reads a story that passes Playwright types while it is read** (such as
  `InsetSource.Element(() => …)`): the story's `Microsoft.Playwright` is now resolved to the tool's
  own, like `Cueline` itself, whatever version the project references (a warning names a mismatch),
  instead of failing with "Method not found".
- **A fourth conformance case**, `04-pointing-things-out`, from the new Wikipedia story that shows
  a clip, a captured inset and an inset from a file. Cases 01–03 are unchanged.
- **`cueline init` asks.** At a keyboard, with no flags, it walks through what you film (web or
  Windows desktop), the test framework, the start address or program, languages and a speech
  engine and voice for each (piper, azure, elevenlabs, google — recorded in `"voices"`), the
  highlight, scrolling and click mark, the picture size, the films folder and the cache retention,
  then shows a summary and asks before writing. Enter all the way down writes the same project as
  before. Flags, `--yes`, redirected input and CI (`CI`, `TF_BUILD`) ask nothing, as before. New
  scaffolds: a desktop project (`Cueline.Desktop.XUnit` or `.NUnit`, the Windows calculator as the
  demo) and a start on your own address or program instead of the demo. Without the wizard:
  `--target web|desktop`, `--start <url|program>`, `--languages en,pl`. A cloud voice is written as
  the built-in engine, with the name of the key it reads. A project is never named like a package it
  references (`Cueline` becomes `CuelineTutorials`).
- **`cueline install ffmpeg`** installs ffmpeg with winget (`Gyan.FFmpeg`) on Windows or Homebrew
  on macOS, prints the `sudo apt-get` line on Linux, and says where ffmpeg is when it is already
  installed. **`cueline install browsers`** installs the Chromium build of the project's own
  Playwright version, read from its build, with the Node.js inside Playwright — no PowerShell
  needed — and says what that download is and where it goes. Both take `--dry-run`.
- **`cueline doctor`** checks the project's browser, prints where ffmpeg and ffprobe are, and puts
  the command that fixes it under every failed check. `cueline doctor --fix` runs the installers
  after asking; without a keyboard it only reports.
- **Azure, ElevenLabs and Google Cloud Text-to-Speech are built in.** `"engine": "azure"`,
  `"elevenlabs"` or `"google"` in `"voices"` calls the service's REST API directly — no script, no
  `"engines"` entry, no new package. Optional per voice: `"rate"` (`"-8%"`, `"+10%"`, `"0.92"`;
  azure, elevenlabs, google), `"style"` (azure) and `"model"` (elevenlabs, `eleven_multilingual_v2`
  by default). A setting the engine does not understand, or a rate out of the service's range, is
  refused when `cueline.json` is read. A busy or failing service (HTTP 429, 500, 502, 503, 504, a
  dropped connection, a timeout) is asked again after a growing wait, at most two minutes at a time
  and five in all. ElevenLabs takes a voice id or a voice's name (an id-shaped value not found as an
  id is tried as a name) and is told the language on the v2.5 models; Google signs in with an API key
  or, failing that, with the service account `GOOGLE_APPLICATION_CREDENTIALS` names, and splits text
  over its 5000-byte limit between sentences. See README, "Voices".
- **Keys have one name each** — `CUELINE_AZURE_SPEECH_KEY`, `CUELINE_AZURE_SPEECH_REGION`,
  `CUELINE_ELEVENLABS_API_KEY`, `CUELINE_GOOGLE_TTS_API_KEY` — read from `dotnet user-secrets` first
  (the store named by the new top-level `"secretsId"`, then the store called `cueline`:
  `dotnet user-secrets set <NAME> <value> --id cueline`), then from the environment. Azure's key and
  region always come from the same place. `CUELINE_SPEECH_KEY`, `CUELINE_SPEECH_REGION`,
  `ELEVENLABS_API_KEY` and `speech:apiKey` / `speech:region` are still read. Keys are looked for only
  when a sentence has to be said, so a fully cached film renders without any. They are never printed,
  and neither is a region that is not a region name — most often a key pasted into the wrong setting.
- **`cueline voices`** lists the voices of each language's engine (`--lang`, `--engine`; Piper from
  its published index), and `cueline voices --sample <lang>` (or `cueline speak --sample <lang>`)
  says one sentence in the voice — or in `--engine`/`--voice`/`--rate` given on the command line — and
  prints where the file is; `--play` opens it. `cueline doctor` says whether each built-in engine's
  key is there; a missing one is a warning, not a failure.
- **The speech cache is unchanged for voices with no settings**: their clips keep their keys. A voice
  with `rate`, `style` or `model` keys its clips with those settings, so a slower reading is never
  served in place of the old one — unless `"cacheAs"` says otherwise.
- **A project's own engine still wins.** An `"engines"` entry called `azure` (or `google`,
  `elevenlabs`) is run as the program it names, exactly as before. **Moving from such a script to the
  built-in engine** changes cache keys when the script applied a rate (one project's own `Cueline-Lektor.ps1`
  read every voice at -8%): with `"rate": "-8%"` alone, every clip is said and paid for again. Add
  `"cacheAs": "<the voice>"` to keep the old keys — see README, "Moving from your own Azure script".
- **The examples use the built-in Azure engine** with `"rate": "-8%"` and `"cacheAs"`, and
  `examples/dotnet/.cueline/scripts/Invoke-AzureTts.ps1` is gone. Their existing clips stay valid.

- **`"paths"` in `cueline.json`** says where things live: `films` (default `artifacts/films` at the
  repository root), `cache` (`.cueline/cache`), `assets` (`.cueline/assets`) and `scripts`
  (`.cueline/scripts`), each relative to `cueline.json` or absolute. `{scripts}`, `{assets}`,
  `{cache}` and `{root}` name them in an engine's `command` and `args` and in the files `look`
  names. A blank path, a cache that is the project itself or a folder above it, and films, assets
  or scripts inside the cache are refused with the setting named.
- **`"cache": { "retentionDays": 90 }`**: after a successful `cueline render` or `cueline speak`
  (never before, so a clip restored from a backup with an old date is used first and kept), spoken
  clips and story folders unused for that many days are removed (90 when left out, `0` keeps
  everything), and Cueline's own `cueline-*` temporary files older than a day. Using a clip counts as
  using it, and so does taking it over from `~/.cueline/speech`. Only a cache folder Cueline made is
  pruned: it writes `CACHEDIR.TAG` and a `.gitignore` of `*` when it creates the folder (which also
  keeps the cache out of git in projects that never ran `cueline init`), and a folder without the
  tag is left alone with a warning. Junctions and symbolic links are never followed; a speech cache
  moved outside the project's cache with `cacheDirectory` is never pruned, and `cacheDirectory`
  inside `work/` or `tmp/` is refused. A story folder is renamed before it is deleted, so it is never
  left half there.
- **`cueline doctor`** finds `cueline.json` by walking up, like every other command, instead of
  looking only in the current folder, and prints every folder as resolved, the cache's size and
  the retention.
- **`cueline init`** writes `.cueline/.gitignore` (ignoring `cache/`), `.cueline/scripts/` and
  `.cueline/assets/`, and its `cueline.json` lists the new keys. The `"tempo"` block it used to
  write is gone: Cueline never read it.
- **Script names.** Scripts in this repository follow PowerShell's Verb-Noun naming, in English.
  The examples' Azure speech script moved from `examples/dotnet/speech/Azure-Tts.ps1` to
  `examples/dotnet/.cueline/scripts/Invoke-AzureTts.ps1`, named by both examples through
  `"paths": { "scripts": "../.cueline/scripts" }`; the Wikipedia example's logo moved to its
  `.cueline/assets/logo.png`.

- `Cueline.NUnit` and `Cueline.Desktop.NUnit` depend on NUnit 4.0.0 or newer and work with NUnit 4
  and 5.
- `Cueline.XUnit` depends on xunit.v3 3.0.0 or newer and works with xunit.v3 3 and 4, on VSTest
  (`xunit.v3.mtp-off`) and on Microsoft.Testing.Platform — see
  [the note on test runners](src/playwright/Cueline.Playwright.XUnit/README.md#test-runner).
- **xUnit is the default.** `cueline init` writes an xUnit v3 project: `net10.0`, `Cueline.XUnit`,
  `xunit.v3.mtp-off` 4.0.2, xunit.runner.visualstudio 4.0.1 and Microsoft.NET.Test.Sdk 18.11.0 —
  on VSTest and with no `global.json`, so a plain `dotnet test` runs it inside any repository.
  `cueline init --framework nunit` or `--framework mstest` writes the NUnit (NUnit 5.0.0,
  NUnit3TestAdapter 6.3.1) or MSTest (MSTest 4.5.2) project instead. The examples and the
  conformance suite are on xUnit too. `Cueline.NUnit`, `Cueline.Desktop.NUnit` and `Cueline.MSTest`
  stay, and are released as before.
- **`Cueline.Desktop.XUnit`**, new: `DesktopTest` for xUnit v3, the same class
  `Cueline.Desktop.NUnit` has for NUnit. Depends on xunit.v3 3.0.0 or newer. Desktop stories never
  run side by side: they share one xUnit collection, and opening the application waits for any other
  desktop story to close. `AfterApplicationClosedAsync` is where an NUnit story would put a
  `[OneTimeTearDown]`; when closing and it both fail, both failures are reported.
- **`cueline render` plays projects on Microsoft.Testing.Platform.** A plain xunit.v3 4.x project
  (or MSTest or NUnit with their platform runner on) is run directly as the program it is, in its
  output folder, with an exact filter on the story's class. Projects on VSTest are run with
  `dotnet test` exactly as before. See [the note on test runners](src/playwright/Cueline.Playwright.XUnit/README.md#test-runner).
- **A story that did not run is no longer cut.** A test runner whose filter matched nothing still
  finishes with exit code 0, and `cueline render` used to cut the previous recording as if it were
  the new one. It now clears what the previous run left behind and stops with "The story did not
  play" when nothing new appears. `cueline stories` and `cueline render` refuse a story class that is
  not public, since no test framework would run it.
