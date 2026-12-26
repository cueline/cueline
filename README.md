# Cueline

> Your Playwright tests already know every step. Cueline gives them a voice.

**[Documentation](https://cueline.maybesolutions.com/docs/)** · [cueline.maybesolutions.com](https://cueline.maybesolutions.com/)

Turn a Playwright test into a narrated tutorial video — in every language you ship — without
recording anything by hand.

## What Cueline is

Cueline turns end-to-end tests into narrated tutorial films. You write a story: ordinary test code,
with a step for each action and the sentence said over it, in every language you ship. Cueline plays
it, records it in time with the speech, and cuts a film per language. With the film come subtitles,
a written step-by-step guide and a picture of every step. The recording has no AI in it. A story is
code, played the same way every time, so the next release makes the same films again.

## How it works

```
story (a test) --records--> the contract files --> cueline render --> films, subtitles, guide
```

1. **Record.** The story runs as a test, in a real browser or on the Windows desktop. Each step
   writes what it did and when.
2. **Contract.** What the test writes is a set of plain files: `steps.json`, `timeline.json`, the
   video. Every thread writes the same files: [the recording contract](docs/contract/README.md).
3. **Render.** `cueline render` says the cues, fits the recording to the speech and writes the films.
   Narration already said costs nothing the second time.

## What it does for you

- **Voices.** Piper by default (free, offline); Cueline Voice, a free program for Polish and English on a
  Windows computer with an NVIDIA card (`cueline install voice`); Azure, ElevenLabs, Google, OpenAI; Windows
  voices (Microsoft does not say clearly whether they may be used in published films, so check its terms).
  `cueline init`, `cueline doctor` and the MCP tool `suggest_voice` say when Cueline Voice can be used.
- **Safer to publish.** `.Redact(...)` covers data before a frame is recorded, and the render warns about
  what it could not cover. Every render reads the finished film for secrets (a warning by default; reading
  pictures needs Windows).
- **Honest narration.** A narrated film says its narration is AI-generated, in its MP4 tags and description
  (`"markAiNarration"`).
- **For agents.** `cueline mcp`, and `cueline mcp --beginner` for people who do not program.

## Threads

Cueline has four threads. Each one plays a story as a test and hands the same files to the same
`cueline` tool. Install the adapter for your test framework; it brings the rest of its thread.
C# packages are named `Cueline.<thread>.<framework>`.

| Thread | Who uses it | What to install |
|---|---|---|
| Playwright (C#) | .NET suites on `Microsoft.Playwright` | `Cueline.Playwright.XUnit`, `.NUnit` or `.MSTest` |
| Selenium (C#) | .NET suites on `Selenium.WebDriver` | `Cueline.Selenium.XUnit`, `.NUnit` or `.MSTest` |
| Desktop, Windows (C#) | Windows applications driven through UI Automation | `Cueline.Desktop.XUnit`, `.NUnit` or `.MSTest` |
| TypeScript | Playwright Test and Cypress suites | npm `@cueline/e2e` |
| The tool, for all four | | `dotnet tool install -g Cueline.Cli`, or npm `@cueline/cli` (no .NET needed) |

Which package brings what, and which types are the supported API:
[Packages](docs/getting-started.md#packages-and-the-supported-api).

## Install

The packages are on [nuget.org](https://www.nuget.org/packages?q=Cueline) and the TypeScript ones on
[npmjs.com](https://www.npmjs.com/org/cueline). The newest version is the top entry of
[CHANGELOG.md](CHANGELOG.md).

On a fresh machine, a coding agent can do the whole setup for you:
[one prompt to paste](docs/install/README.md).

## Quick start in C#

You need the .NET 10 SDK.

```
dotnet tool install -g Cueline.Cli
cueline init my-tutorials --start https://localhost:5001 && cd my-tutorials   # your application's address
dotnet build
cueline install ffmpeg        # once per machine
cueline install browsers      # once per Playwright version
cueline install piper         # the default voice: free, no account; it names its licence and asks first
cueline doctor                # what is still missing, and the command that fixes it
cueline render bin/Debug/net10.0/MyTutorials.dll how-to-get-started
```

The first story is a skeleton: it opens your application at `"url"` in `cueline.json` and checks
that the page has loaded. Add a step for each thing a person does, and render again. The film, its
subtitles and its guide are in `artifacts/films`. Already have tests? Run
`cueline init` in that test project's folder: it adds Cueline and shows every change first.
More: [Getting started](docs/getting-started.md).

## Quick start in TypeScript

You need Node.js. No .NET anywhere.

```
npm init playwright@latest
npm i -D @cueline/cli @cueline/e2e
npx --no-install cueline init
npx --no-install cueline doctor
npx --no-install cueline render how-to-get-started
```

`cueline init` finds Playwright Test in `package.json` and adds Cueline beside the tests, with a
first story to fill in; set `"url"` in `cueline.json` to your application's address. `cueline doctor` names what the machine still lacks. Cypress works too.
More: [Cueline for TypeScript](docs/typescript/README.md).

## Documentation

The knowledge base, **<https://cueline.maybesolutions.com/docs/>**, has every page below, with `cueline.json` key by key. Every topic has
a page in [docs/](docs/README.md): getting started and the packages, `cueline.json`,
rendering, insets and the written guide, redaction, social formats, the camera, Selenium, the Windows
desktop and Sandbox, narration and pronunciation, TypeScript, the recording contract, AI agents and MCP.

## Licence and disclaimer

Cueline is under the [MIT licence](LICENSE), Copyright (c) 2026 Maybe Solutions. What it downloads or
carries from others, the voices included, has licences of its own:
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

**Disclaimer.** Cueline is provided "as is", without warranty of any kind. Check what it makes (films,
guides, subtitles, narration) before you publish it: that it is correct, that it shows no secrets or
personal data, and that you may use the voices and music in it. Every render reads the
finished film for secrets, and `cueline scan` reads one on demand; neither replaces looking.

Contributing: [docs/CONTRIBUTING.md](docs/CONTRIBUTING.md). Security: [.github/SECURITY.md](.github/SECURITY.md).
