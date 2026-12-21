# Third-party notices

Cueline is MIT-licensed, copyright Maybe Solutions (`LICENSE`). This file lists the software and
material of others that Cueline **redistributes** — inside its NuGet and npm packages, the standalone
program or this repository — with their licences, and the software it **downloads or calls** on your
machine without redistributing it.

What is redistributed, in short:

| Where | Third-party content | Licences |
|---|---|---|
| The library packages (`Cueline`, `Cueline.Playwright`, `Cueline.Selenium`, `Cueline.Desktop` and their adapters) | none: only Cueline's own code; Playwright, Selenium and the test frameworks are NuGet dependencies, installed from their publishers | — |
| The `cueline` .NET tool (`Cueline.Cli.<rid>` packages) | Microsoft.Playwright with its driver and Node.js, the Model Context Protocol SDK, two Windows SDK files (Windows packages only) | MIT, Apache-2.0, the Windows SDK licence; see below |
| The standalone program and `@cueline/cli-<platform>` | the same as the tool, and the .NET runtime | MIT, Apache-2.0, the Windows SDK licence |
| `@cueline/e2e`, `@cueline/cli` | none | — |

The tool packages, the standalone program and the platform npm packages carry this file beside the
program, and the Playwright driver keeps its own `LICENSE`, `NOTICE` and `ThirdPartyNotices.txt`
(`.playwright/package`) and Node.js its `LICENSE` (`.playwright/node`).

Checked on 2026-12-17; the licences are the publishers' to change, so check before you rely on them.

## The `cueline` .NET tool (`Cueline.Cli` on nuget.org)

`dotnet tool install` takes a small pointer package, `Cueline.Cli`, and the package of the machine's
platform, `Cueline.Cli.<rid>`. Each platform package carries:

| Part | Version | Licence | Source |
|---|---|---|---|
| `Microsoft.Playwright.dll`, `playwright.ps1` | 1.66.1 | MIT | <https://github.com/microsoft/playwright-dotnet> |
| The Playwright driver (`.playwright/package`) | 1.66.1 | Apache-2.0, with its `NOTICE` (code derived from Puppeteer, Apache-2.0) and `ThirdPartyNotices.txt` | <https://github.com/microsoft/playwright> |
| Node.js of that platform, run by the driver (`.playwright/node`) | the one Playwright 1.66.1 ships | MIT, with Node's own notices (`.playwright/node/LICENSE`) | <https://github.com/nodejs/node> |
| `Microsoft.Bcl.AsyncInterfaces.dll` (a dependency of Microsoft.Playwright) | 6.0.0 | MIT | <https://github.com/dotnet/runtime> |
| The Model Context Protocol SDK | see its section below | Apache-2.0, MIT | see below |
| Windows OCR files (`ocr/`, Windows packages only) | see its section below | the Windows SDK licence, MIT | see below |

Playwright's browsers are not in any package: `cueline install browsers` (and Playwright's own
`playwright.ps1 install`) downloads them from Microsoft's servers onto your machine.

## Piper (downloaded by `cueline install piper`)

The ready-built program of the last release of Piper, **2023.11.14-2**, from
<https://github.com/rhasspy/piper/releases/tag/2023.11.14-2>. The repository is archived; Piper went
on as [OHF-Voice/piper1-gpl](https://github.com/OHF-Voice/piper1-gpl), a Python package under the
GPL-3.0, which Cueline does not install (on macOS it tells you to, with `pipx install piper-tts`).

| Part of the download | Licence | Source |
|---|---|---|
| Piper (`piper`, `piper.exe`) | MIT | <https://github.com/rhasspy/piper> (`LICENSE.md`) |
| piper-phonemize | MIT | <https://github.com/rhasspy/piper-phonemize> |
| espeak-ng (`libespeak-ng`, `espeak-ng.dll`, `espeak-ng-data/`) | GPL-3.0-or-later | <https://github.com/rhasspy/espeak-ng>, a fork of <https://github.com/espeak-ng/espeak-ng> |
| ONNX Runtime (`libonnxruntime`, `onnxruntime.dll`) | MIT | <https://github.com/microsoft/onnxruntime> |

The archives are checked against these SHA-256 values, pinned in `src/cli/Cueline.Cli/Installers/Piper.cs`
(the release publishes no checksums; the values were computed from the release's files and match
those pinned independently by other projects, e.g. SubtitleEdit):

| Archive | SHA-256 |
|---|---|
| `piper_windows_amd64.zip` | `f3c58906402b24f3a96d92145f58acba6d86c9b5db896d207f78dc80811efcea` |
| `piper_linux_x86_64.tar.gz` | `a50cb45f355b7af1f6d758c1b360717877ba0a398cc8cbe6d2a7a3a26e225992` |
| `piper_linux_aarch64.tar.gz` | `fea0fd2d87c54dbc7078d0f878289f404bd4d6eea6e7444a77835d1537ab88eb` |

The macOS archives of that release are not installed: they lack the ONNX Runtime and espeak-ng
libraries the program needs.

A file `SOURCE.txt` beside the installed program repeats where it came from, its hash and these
licences.

## Piper voices (downloaded by `cueline install piper`)

From <https://huggingface.co/rhasspy/piper-voices>, whose repository is tagged MIT. **Each voice has a
licence of its own**, named in the `MODEL_CARD` beside it in that repository — usually the licence of
the dataset it was trained on. `cueline install piper` reads it, shows it when the voice is installed,
and keeps the card as `<voice>.MODEL_CARD.md` next to the model. Read it before you publish films
narrated by that voice.

The voices Cueline suggests, as their model cards say:

| Voice | Licence in its model card | Dataset |
|---|---|---|
| `en_US-ljspeech-high` | public domain (trained from scratch on the LJ Speech dataset, not fine-tuned from another voice) | <https://keithito.com/LJ-Speech-Dataset/> |
| `pl_PL-gosia-medium` | CC0 | <https://github.com/OHF-Voice/voice-datasets> |
| `de_DE-thorsten-medium` | CC0 | see its model card |
| `fr_FR-siwis-medium` | CC-BY 4.0 (attribution required) | see its model card |
| `es_ES-davefx-medium` | CC0 | see its model card |

These five are pinned at revision `e7229f7d33a10e145e109b886d661984201ac3c4` of the voice repository,
each file by its SHA-256. Any other voice is checked against the hashes Hugging Face's API gives for
it at the current revision: the LFS SHA-256 of the model, and git's SHA-1 of the small files.

Many Piper voices were fine-tuned from an earlier voice (most from `en_US-lessac`, whose dataset has
a licence of its own); their cards say so under "Training". The suggested Polish, German, French and
Spanish voices are among them; `en_US-ljspeech-high` is not. Cueline makes no claim beyond what the
cards say.

The card of `en_US-lessac` names as its dataset the Blizzard 2013 Lessac data, whose licence
(<https://www.cstr.ed.ac.uk/projects/blizzard/2013/lessac_blizzard2013/license.html>) grants its use
"exclusively for Research Purposes". Whether a voice fine-tuned from `en_US-lessac` is bound by that
licence is a question for your own lawyer, not one the cards answer. For films you publish
commercially, `en_US-ljspeech-high` (trained from scratch on a public-domain dataset) and the cloud
engines carry no such question. `cueline install piper` prints this as a warning for every voice whose
card names Lessac.

## Windows OCR (used by `cueline scan`)

`Windows.Media.Ocr`, part of Windows 10 and 11. The OCR engine itself is Windows', and nothing is
downloaded. It is called through two files carried in the tool's `ocr/` folder, taken from the
NuGet package `Microsoft.Windows.SDK.NET.Ref` 10.0.19041.57 — the same two files every .NET
application built for a Windows target carries beside it:

| File | Licence |
|---|---|
| `Microsoft.Windows.SDK.NET.dll` (the Windows SDK projection) | the package's licence, the Microsoft Windows SDK licence: <https://aka.ms/WinSDKLicenseURL> |
| `WinRT.Runtime.dll` | the same package's licence; built from C#/WinRT, which is MIT: <https://github.com/microsoft/CsWinRT> |

## The Model Context Protocol C# SDK (in the `cueline` tool, for `cueline mcp`)

`cueline mcp` is built on the official C# SDK of the Model Context Protocol, carried in the tool
package as a NuGet dependency of `Cueline.Cli`. Only the core package is used — not the hosting
package, which would add the generic host and dependency injection.

| Package | Version | Licence | Source |
|---|---|---|---|
| `ModelContextProtocol.Core` | 2.5.0 | Apache-2.0 | <https://github.com/modelcontextprotocol/csharp-sdk> |
| `Microsoft.Extensions.AI.Abstractions` (its dependency) | 11.1.0 | MIT | <https://github.com/dotnet/extensions> |
| `Microsoft.Extensions.Logging.Abstractions` (its dependency) | 11.0.1 | MIT | <https://github.com/dotnet/runtime> |
| `Microsoft.Extensions.DependencyInjection.Abstractions` (theirs) | 11.0.1 | MIT | <https://github.com/dotnet/runtime> |

## The standalone program (GitHub Release archives)

`cueline-<version>-<rid>.zip` / `.tar.gz`, made by `tools/standalone/publish.sh`, and the npm platform
packages `@cueline/cli-<platform>`, made from the same program by `tools/release/pack-npm.ps1`, carry
everything the tool package of that platform carries (above), and the runtime the tool takes from the
machine:

| Part | Licence | Source |
|---|---|---|
| The .NET runtime (self-contained, inside `cueline`) | MIT, with the runtime's own third-party notices | <https://github.com/dotnet/runtime> (`THIRD-PARTY-NOTICES.TXT`) |

The npm platform packages leave out the Windows OCR files on every platform but Windows, as the
tool packages do.

Beside the program every archive has `LICENSE.txt` (Cueline's MIT licence) and this file,
`THIRD-PARTY-NOTICES.md`.

## The TypeScript package (`@cueline/e2e`)

`packages/e2e` bundles no third-party code: it has no runtime dependencies, and the browser scripts it
copies in at build time are Cueline's own (`src/core/Cueline/Browser`). The test runners are peer dependencies
the project installs itself; the rest is used only to build the package, never shipped.

| Package | Version | Licence | Used as |
|---|---|---|---|
| `@playwright/test` | 1.66.1 | Apache-2.0 | optional peer dependency; dev dependency of the package |
| `cypress` | 16.6.0 | MIT | optional peer dependency; dev dependency of the package (its types) |
| `typescript` | 7.1.2 | Apache-2.0 | builds the package |
| `@types/node` | 24.19.5 | MIT | types for the build |

## Material in this repository, not in any package

| Path | What | Licence |
|---|---|---|
| `assets/brand/`, `test/fixtures/**/.cueline/assets/*.png` | Cueline's own mark and pictures of Cueline's own example pages | MIT, as Cueline |

## Software Cueline calls but neither ships nor downloads itself

ffmpeg is installed by `cueline install ffmpeg` through the system's package manager (winget's
`Gyan.FFmpeg` build on Windows, Homebrew on macOS; on Linux it prints the `apt-get`/`dnf` command).
Those builds are GPL-licensed; Cueline runs ffmpeg as a separate program and carries none of it.
Selenium WebDriver and its browser drivers, and the test frameworks (xUnit, NUnit, MSTest), come as
NuGet dependencies from their own publishers.
