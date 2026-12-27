# Architecture

Cueline is two halves that share nothing but files. The **tests** play a story and write down what
happened; **`cueline`** says the story, cuts the films and writes the guide. Between them is the
[recording contract](contract/README.md): a handful of JSON files and a video in folders, and a few
environment variables. Everything below follows from that split.

![One cueline render: describe, speak, measure, record, cut](diagrams/flow.svg)

## One render

`cueline render` drives the tests through the contract, one run at a time, and checks after each run
that it wrote its file:

1. **Describe.** The test reads the story without a browser and writes `steps.json`: every step, its
   cues in every language, its chapters.
2. **Speak.** `cueline` says every cue with the project's voices and writes `voice.json`. Speech already
   said is taken from the cache, so it is paid for once.
3. **Measure.** The test plays every step at a viewer's pace and writes `actions.json`, how long each
   action takes. Skipped while the story is unchanged.
4. **Record.** The test films the story, waiting for each sentence, and writes `timeline.json` beside
   the video.
5. **Cut.** `cueline` cuts the film per language to the speech, with subtitles, chapters, description,
   the written guide and a still of every step.

A .NET project gives `cueline` the built test assembly; any other gives it a command, `"test.command"` in
`cueline.json`, that runs its tests. The details of every run: [One render, run by run](contract/README.md#one-render-run-by-run).

## The packages

![The packages and what they depend on](diagrams/packages.svg)

| Layer | Packages | What it does |
|---|---|---|
| Core | `Cueline` | the story model (`Story`, `Step`, cues, chapters, insets), the camera and look interfaces, the contract's files; the build-time checks of meta and settings come inside it as an analyzer |
| Thread | `Cueline.Playwright`, `Cueline.Selenium`, `Cueline.Desktop` | play a story on one driver: the stage, the camera that moves the cursor and lights the target, the clapperboard, the recording of a take |
| Adapter | `Cueline.<thread>.XUnit`, `.NUnit`, `.MSTest` | the base class (`PlaywrightStoryTest`, `SeleniumStoryTest`, `DesktopStoryTest`) that makes a story a test of that framework |
| Tool | `Cueline.Cli` (.NET tool), `@cueline/cli` (npm) | the `cueline` command: `init`, `doctor`, `install`, `render`, `describe`, `index`, `mcp`, `scan`; the renderer is inside it |
| TypeScript | `@cueline/e2e` | the story model and the contract for Playwright Test and Cypress |

The npm `@cueline/cli` and the .NET tool are the same program: the npm one is the self-contained build
of `Cueline.Cli` for each platform, so a TypeScript project needs no .NET. The versions of every package
and of what each one brings: [Packages and versions](https://cueline.maybesolutions.com/docs/architecture/).

## External dependencies

Cueline takes no dependency it does not need. The versions are the ones this release is built on
(`Directory.Packages.props`, `global.json`, the `package.json` files); where a package lets your project
choose, the floor it accepts is given too.

| Dependency | Version | Where | Why |
|---|---|---|---|
| .NET SDK | 10.0.100 or newer (net10.0; `net10.0-windows` for the desktop) | everything .NET | the libraries, the adapters and the `cueline` .NET tool |
| `Microsoft.Playwright` | 1.66.1 | `Cueline.Playwright`, and through it `Cueline.Cli` | the Playwright thread |
| `Selenium.WebDriver` | 4.55.0 | `Cueline.Selenium` | the Selenium thread |
| `xunit.v3.extensibility.core` | 3.0.0 or newer (xunit.v3 3 or 4) | the xUnit adapters | your test framework |
| `NUnit` | 4.0.0 or newer (built with 5.0.0) | the NUnit adapters | your test framework |
| `MSTest.TestFramework` | 4.0.0 or newer (built with 4.5.3) | the MSTest adapters | your test framework |
| `ModelContextProtocol.Core` | 2.5.0 | `Cueline.Cli` | `cueline mcp`, inside the tool only |
| `Microsoft.CodeAnalysis.CSharp` | 4.5.0 (any compiler from VS 2022 17.5 / .NET 7 SDK on) | the analyzer in `Cueline` | the build-time checks of a story; not shipped to your program |
| `JsonSchema.Net` | 8.0.5 | the conformance tests only | checks the contract files; not shipped |
| Node.js | 20 or newer | `@cueline/e2e`, `@cueline/cli` | the TypeScript packages |
| `@playwright/test` | 1.45.0 or newer, optional | `@cueline/e2e` | Playwright Test stories |
| `cypress` | 13.0.0 or newer, optional | `@cueline/e2e` | Cypress stories |
| ffmpeg, ffprobe | any; a build with libass for the vertical and square versions | `cueline render` | cuts the film, measures the speech, records desktop windows |
| Piper | release 2023.11.14-2, downloaded by `cueline install piper` | `cueline` | the free offline voice |
| Cloud voices (Azure, ElevenLabs, Google, OpenAI) | the service's API, with your own key | `cueline` | optional voices |
| Windows OCR | the one in Windows | `cueline scan` | reads pictures; Windows only |

## Why it is built this way

- **Any language can be a thread.** The renderer never loads a test framework; it reads files. A new
  language keeps the contract and gets narration, the cut and the guide for nothing. The
  [conformance cases](contract/README.md#conformance) hold every thread to the same `steps.json`, byte for
  byte.
- **The narration comes first.** A story is read before anything is recorded, so the speech exists
  before the picture, and the recording waits for each sentence instead of the film being stretched
  afterwards.
- **The same film every time.** A story is code. There is no AI in the recording; a release makes the
  same films as the last one, changed only where the application changed.
- **One adapter to install.** An adapter brings its thread and the core; a Selenium project has no
  Playwright, and a Cypress project no Playwright Test.

## The repository

| Folder | What is in it |
|---|---|
| `src/core` | `Cueline` and its analyzer |
| `src/playwright`, `src/selenium`, `src/desktop` | each thread's library and its three adapters |
| `src/cli` | `Cueline.Cli` (the `cueline` command), `Cueline.Render` (narration and the cut), `Cueline.Ocr.Windows` (the OCR of `cueline scan`) |
| `packages/e2e`, `packages/cli` | the npm packages `@cueline/e2e` and `@cueline/cli` |
| `test` | unit tests, the conformance cases and the browser and desktop tests run by hand |
| `docs` | this documentation; `docs/schema` and `docs/contract` hold the JSON Schemas |
| `tools` | releasing and the standalone program |

How to build, test and release: [Contributing](CONTRIBUTING.md).
