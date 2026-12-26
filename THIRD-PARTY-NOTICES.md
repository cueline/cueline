# Third-party notices

Cueline is MIT-licensed, copyright Maybe Solutions (`LICENSE`). This file lists the software and
material of others that Cueline **redistributes** — inside its NuGet and npm packages, the standalone
program or this repository — with their licences, and the software it **downloads or calls** on your
machine without redistributing it.

What is redistributed, in short:

| Where | Third-party content | Licences |
|---|---|---|
| The library packages (`Cueline`, `Cueline.Playwright`, `Cueline.Selenium`, `Cueline.Desktop` and their adapters) | none: only Cueline's own code; Playwright, Selenium and the test frameworks are NuGet dependencies, installed from their publishers | — |
| The `cueline` .NET tool (`Cueline.Cli` and its `Cueline.Cli.<rid>` packages, the only tool packages) | Microsoft.Playwright with its driver, Node.js and the Codicons font inside the driver, Microsoft.Bcl.AsyncInterfaces, Microsoft.Extensions.\*, System.Diagnostics.DiagnosticSource, the Model Context Protocol SDK, two Windows SDK files (Windows packages only) | MIT, Apache-2.0, CC BY 4.0, the Windows SDK licence; see below |
| The standalone program and `@cueline/cli-<platform>` | the same as the tool, and the .NET runtime | the same, and the runtime's notices; the runtime is MIT on Linux and macOS and under the .NET Library License on Windows |
| `@cueline/e2e`, `@cueline/cli` | none | — |

The tool packages, the standalone program and the platform npm packages carry this file beside the
program; it ends with the full text of every licence that asks for its text to travel with the code
([Licence texts](#licence-texts)). The Playwright driver keeps its own `LICENSE`, `NOTICE` and
`ThirdPartyNotices.txt` (`.playwright/package`) and Node.js its `LICENSE` (`.playwright/node`). The
standalone program and the platform npm packages also carry the .NET runtime's own `LICENSE.TXT` and
`THIRD-PARTY-NOTICES.TXT` in `licenses/dotnet-runtime/`, copied from the runtime pack the program was
published with; on Windows also the .NET Library License, `licenses/dotnet-runtime/DOTNET-LIBRARY-LICENSE.txt`.
The tool packages and the standalone program carry the `THIRD-PARTY-NOTICES.TXT` of Microsoft.Bcl.AsyncInterfaces
and of each Microsoft.Extensions.\* and System.Diagnostics.DiagnosticSource package that has one, in
`licenses/<package>/`. The Windows packages carry the Windows SDK licence in `ocr/WINDOWS-SDK-LICENSE.txt`.

Cueline's own code is MIT; the Microsoft components in it stay under Microsoft's terms, which apply to whoever uses the program.

No package and no archive contains a speech model, a voice or other model weights: the voices are
downloaded or called at run time ([below](#what-cueline-downloads-or-calls-at-run-time)).

Names of third-party products and services in this file and in Cueline's documentation are
trademarks of their owners; their use does not mean that the owners endorse Cueline.

Checked on 2026-12-26; the licences are the publishers' to change, so check before you rely on them.

## The `cueline` .NET tool (`Cueline.Cli` on nuget.org)

`dotnet tool install` takes a small pointer package, `Cueline.Cli`, and the package of the machine's
platform, `Cueline.Cli.<rid>`. Each platform package carries:

| Part | Version | Licence | Source |
|---|---|---|---|
| `Microsoft.Playwright.dll`, `playwright.ps1` | 1.66.1 | MIT | <https://github.com/microsoft/playwright-dotnet> |
| The Playwright driver (`.playwright/package`) | 1.66.1 | Apache-2.0, with its `NOTICE` (code derived from Puppeteer, Apache-2.0) and `ThirdPartyNotices.txt` | <https://github.com/microsoft/playwright> |
| Node.js of that platform, run by the driver (`.playwright/node`) | the one Playwright 1.66.1 ships | MIT, with Node's own notices (`.playwright/node/LICENSE`) | <https://github.com/nodejs/node> |
| The Codicons font (`codicon*.ttf`, in the driver's trace viewer, recorder and dashboard) | the one Playwright 1.66.1 ships | CC BY 4.0 (the icons), MIT (code); see [Codicons](#codicons) | <https://github.com/microsoft/vscode-codicons> |
| `Microsoft.Bcl.AsyncInterfaces.dll` (a dependency of Microsoft.Playwright) | 6.0.0 | MIT | <https://github.com/dotnet/runtime> |
| The Model Context Protocol SDK | see its section below | Apache-2.0, MIT | see below |
| Windows OCR files (`ocr/`, Windows packages only) | see its section below | the Windows SDK licence, MIT | see below |

`Microsoft.Playwright.dll` is copyright (c) 2020 Darío Kondratiuk (the copyright line of
<https://github.com/microsoft/playwright-dotnet/blob/main/LICENSE>); `Microsoft.Bcl.AsyncInterfaces.dll`
is copyright (c) .NET Foundation and Contributors. Their MIT texts are under [Licence texts](#licence-texts).

Playwright's browsers are not in any package: `cueline install browsers` (and Playwright's own
`playwright.ps1 install`) downloads them from Microsoft's servers onto your machine.

## What Cueline downloads or calls at run time

None of the following is inside a NuGet package, an npm package or a standalone archive of Cueline; no
package contains a speech model or model weights. Cueline downloads them onto your machine when you ask
for it, or calls them, and each comes under its own licence or terms:

| What | How Cueline gets it | Licence or terms |
|---|---|---|
| Piper, the program (2023.11.14-2) with piper-phonemize, espeak-ng and ONNX Runtime | `cueline install piper` downloads it from Piper's GitHub release | MIT; espeak-ng GPL-3.0-or-later ([Piper](#piper-downloaded-by-cueline-install-piper)) |
| Piper voices (the `.onnx` models and their `MODEL_CARD`) | `cueline install piper` downloads them from Hugging Face | each voice its own, named in its model card ([Piper voices](#piper-voices-downloaded-by-cueline-install-piper)) |
| Cueline Voice, a separate program for local Polish and English voices | `cueline install cueline-voice` (Windows) downloads its release from <https://github.com/cueline/cueline-voice/releases>, checked by SHA-256, and runs its installer, asking before each download; Cueline calls it on your own computer | MIT, with its own `THIRD-PARTY-NOTICES.md` for its models and the software it carries |
| Windows voices (`windows`) | the voices installed in Windows, called through Windows | Microsoft's terms for Windows |
| Azure AI Speech (`azure`), ElevenLabs (`elevenlabs`), Google Cloud Text-to-Speech (`google`), OpenAI (`openai`) | called over the network with your key; the narration text is sent to the provider | your agreement with the provider. Whether you may publish the audio depends on your plan: Microsoft grants the right to use the audio of its prebuilt neural voices, "including for commercial purposes", to customers of the paid tier only; ElevenLabs' free plan is for non-commercial use. Microsoft and OpenAI also require you to tell listeners that the voice is AI-generated |
| Playwright's browsers | `cueline install browsers` downloads them from Microsoft's servers | the browsers' own licences |
| ffmpeg | `cueline install ffmpeg` uses the system's package manager | GPL builds ([below](#software-cueline-calls-but-neither-ships-nor-downloads-itself)) |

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
| `fr_FR-siwis-medium` | CC-BY 4.0 (attribution required, see below) | <https://hdl.handle.net/10283/2353> |
| `es_ES-davefx-medium` | CC0 | see its model card |

**Attribution for `fr_FR-siwis-medium`.** Its model card names as its dataset the SIWIS French Speech
Synthesis Database, CC BY 4.0. Credit it where you publish a film narrated by this voice, e.g.: *Voice
trained on "The SIWIS French Speech Synthesis Database" by Junichi Yamagishi, Pierre-Edouard Honnet,
Philip Garner and Alexandros Lazaridis (University of Edinburgh, The Centre for Speech Technology
Research), <https://hdl.handle.net/10283/2353>, licensed under CC BY 4.0
(<https://creativecommons.org/licenses/by/4.0/>).*

These five are pinned at revision `e7229f7d33a10e145e109b886d661984201ac3c4` of the voice repository,
each file by its SHA-256. Any other voice is checked against the hashes Hugging Face's API gives for
it at that same revision: the size, the LFS SHA-256 of the model, and git's SHA-1 of the small files.

Many Piper voices were fine-tuned from an earlier voice (most from `en_US-lessac`, whose dataset has
a licence of its own); their cards say so under "Training". The suggested Polish, German, French and
Spanish voices are among them; `en_US-ljspeech-high` is not. Cueline makes no claim beyond what the
cards say.

The card of `en_US-lessac` names as its dataset the Blizzard 2013 Lessac data, whose licence
(<https://www.cstr.ed.ac.uk/projects/blizzard/2013/lessac_blizzard2013/license.html>) grants its use
"exclusively for Research Purposes". Whether a voice fine-tuned from `en_US-lessac` is bound by that
licence is a question for your own lawyer, not one the cards answer. For films you publish
commercially, `en_US-ljspeech-high` (trained from scratch on a public-domain dataset) avoids the
question. A cloud voice avoids it only on a plan whose terms grant you the right to use its audio,
usually a paid one: Azure, for example, grants that right to customers of its paid tier only, and
ElevenLabs' free plan is for non-commercial use. `cueline install piper` prints this as a warning for every voice whose
card names Lessac.

## Windows OCR (used by the secret scan: after every render, and `cueline scan`)

`Windows.Media.Ocr`, part of Windows 10 and 11. The OCR engine itself is Windows', and nothing is
downloaded. It is called through two files carried in the tool's `ocr/` folder, taken from the
NuGet package `Microsoft.Windows.SDK.NET.Ref` 10.0.19041.57 — the same two files every .NET
application built for a Windows target carries beside it:

| File | Licence |
|---|---|
| `Microsoft.Windows.SDK.NET.dll` (the Windows SDK projection) | the package's licence, the Microsoft Windows SDK licence: <https://aka.ms/WinSDKLicenseURL> |
| `WinRT.Runtime.dll` | the same package's licence; built from C#/WinRT, which is MIT, copyright (c) Microsoft Corporation: <https://github.com/microsoft/CsWinRT> (text under [Licence texts](#licence-texts)) |

The package names its licence only by that link (`licenseUrl`) and carries the copyright line
"© Microsoft Corporation. All rights reserved."; the licence's terms are Microsoft's, and their text, taken
from that address, is beside the two files, in `ocr/WINDOWS-SDK-LICENSE.txt`.

Cueline's own code is MIT; the Microsoft components in it stay under Microsoft's terms, which apply to whoever uses the program.

## Codicons

The Playwright driver in every tool package and standalone program carries the Codicons icon font
(`codicon*.ttf`, in `.playwright/package/lib/vite/`) for its trace viewer, recorder and dashboard,
unmodified. Codicons are by Microsoft and contributors, from <https://github.com/microsoft/vscode-codicons>,
licensed under the Creative Commons Attribution 4.0 International licence (CC BY 4.0,
<https://creativecommons.org/licenses/by/4.0/legalcode>); the code in that repository is MIT
(`LICENSE-CODE`). The font is provided as is, without warranties, as section 5 of that licence says.

## The Model Context Protocol C# SDK (in the `cueline` tool, for `cueline mcp`)

`cueline mcp` is built on the official C# SDK of the Model Context Protocol, carried in the tool
package as a NuGet dependency of `Cueline.Cli`. Only the core package is used — not the hosting
package, which would add the generic host and dependency injection.

| Package | Version | Licence | Source |
|---|---|---|---|
| `ModelContextProtocol.Core` | 2.5.0 | Apache-2.0 AND MIT (the package says Apache-2.0; the repository's `LICENSE` keeps MIT for contributions not yet relicensed) | <https://github.com/modelcontextprotocol/csharp-sdk> |
| `Microsoft.Extensions.AI.Abstractions` (its dependency) | 11.1.0 | MIT, copyright (c) .NET Foundation | <https://github.com/dotnet/extensions> |
| `Microsoft.Extensions.Logging.Abstractions` (its dependency) | 11.0.1 | MIT, copyright (c) .NET Foundation and Contributors | <https://github.com/dotnet/runtime> |
| `Microsoft.Extensions.DependencyInjection.Abstractions` (theirs) | 11.0.1 | MIT, copyright (c) .NET Foundation and Contributors | <https://github.com/dotnet/runtime> |
| `System.Diagnostics.DiagnosticSource` (theirs) | 11.0.1 | MIT, copyright (c) .NET Foundation and Contributors | <https://github.com/dotnet/runtime> |

The SDK's `LICENSE` (Apache-2.0 and MIT) and its `THIRD-PARTY-NOTICES.txt` are reproduced in full, and
the MIT texts of the Microsoft packages, under [Licence texts](#licence-texts).

## The standalone program (GitHub Release archives)

`cueline-<version>-<rid>.zip` / `.tar.gz`, made by `tools/standalone/publish.sh`, and the npm platform
packages `@cueline/cli-<platform>`, made from the same program by `tools/release/pack-npm.ps1`, carry
everything the tool package of that platform carries (above), and the runtime the tool takes from the
machine:

| Part | Licence | Source |
|---|---|---|
| The .NET runtime (self-contained, inside `cueline`) | Linux and macOS: MIT. Windows: the [.NET Library License](https://dotnet.microsoft.com/dotnet_library_license.htm) ([why](https://github.com/dotnet/core/blob/main/license-information-windows.md)), its text in `licenses/dotnet-runtime/DOTNET-LIBRARY-LICENSE.txt`. With the runtime's own licence file and third-party notices beside the program, in `licenses/dotnet-runtime/` | <https://github.com/dotnet/runtime> |

The npm platform packages leave out the Windows OCR files on every platform but Windows, as the
tool packages do.

Beside the program every archive has `LICENSE.txt` (Cueline's MIT licence), this file,
`THIRD-PARTY-NOTICES.md`, and `licenses/dotnet-runtime/LICENSE.TXT` and `THIRD-PARTY-NOTICES.TXT`, the
runtime's own, copied by the publish from the runtime pack it used (`tools/standalone/publish.sh` stops
if they are missing). The Windows ones also have `licenses/dotnet-runtime/DOTNET-LIBRARY-LICENSE.txt` and
`ocr/WINDOWS-SDK-LICENSE.txt`. The npm platform packages have `LICENSE` and this file at their root and the
program, with `licenses/dotnet-runtime/`, in `bin/`.

Cueline's own code is MIT; the Microsoft components in it stay under Microsoft's terms, which apply to whoever uses the program.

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

## Licence texts

The full texts, copied from the sources named above each one: the repository's `LICENSE` at the commit
the package was built from (its `.nuspec` names the commit), or the file inside the package.

### Microsoft.Playwright (`Microsoft.Playwright.dll`, `playwright.ps1`)

From `LICENSE` of <https://github.com/microsoft/playwright-dotnet> at commit `5968b92` (version 1.66.1).

```text
MIT License

Copyright (c) 2020 Darío Kondratiuk

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

### Microsoft.Bcl.AsyncInterfaces, Microsoft.Extensions.Logging.Abstractions, Microsoft.Extensions.DependencyInjection.Abstractions, System.Diagnostics.DiagnosticSource

From `LICENSE.TXT` inside the `Microsoft.Bcl.AsyncInterfaces` 6.0.0 package; the same text, word for
word, is `LICENSE.TXT` of the .NET runtime (`src/runtime` of <https://github.com/dotnet/dotnet> at
commit `d203efb`), from which the 11.0.1 packages were built. Their own third-party notices are in
`THIRD-PARTY-NOTICES.TXT` inside each of those packages.

```text
The MIT License (MIT)

Copyright (c) .NET Foundation and Contributors

All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

### Microsoft.Extensions.AI.Abstractions

From `LICENSE` of <https://github.com/dotnet/extensions> at commit `ec513f2` (version 11.1.0).

```text
The MIT License (MIT)

Copyright (c) .NET Foundation. All rights reserved.

All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

### C#/WinRT (`WinRT.Runtime.dll`)

From `LICENSE` of <https://github.com/microsoft/CsWinRT>.

```text
MIT License

Copyright (c) Microsoft Corporation.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE
```

### The Model Context Protocol C# SDK (`ModelContextProtocol.Core`)

`LICENSE` of <https://github.com/modelcontextprotocol/csharp-sdk> at commit `4e4544d` (version 2.5.0),
in full:

```text
The MCP project is undergoing a licensing transition from the MIT License to the Apache License, Version 2.0 ("Apache-2.0"). All new code and specification contributions to the project are licensed under Apache-2.0. Documentation contributions (excluding specifications) are licensed under CC-BY-4.0.

Contributions for which relicensing consent has been obtained are licensed under Apache-2.0. Contributions made by authors who originally licensed their work under the MIT License and who have not yet granted explicit permission to relicense remain licensed under the MIT License.

No rights beyond those granted by the applicable original license are conveyed for such contributions.

---

                                 Apache License
                           Version 2.0, January 2004
                        http://www.apache.org/licenses/

   TERMS AND CONDITIONS FOR USE, REPRODUCTION, AND DISTRIBUTION

   1. Definitions.

      "License" shall mean the terms and conditions for use, reproduction,
      and distribution as defined by Sections 1 through 9 of this document.

      "Licensor" shall mean the copyright owner or entity authorized by
      the copyright owner that is granting the License.

      "Legal Entity" shall mean the union of the acting entity and all
      other entities that control, are controlled by, or are under common
      control with that entity. For the purposes of this definition,
      "control" means (i) the power, direct or indirect, to cause the
      direction or management of such entity, whether by contract or
      otherwise, or (ii) ownership of fifty percent (50%) or more of the
      outstanding shares, or (iii) beneficial ownership of such entity.

      "You" (or "Your") shall mean an individual or Legal Entity
      exercising permissions granted by this License.

      "Source" form shall mean the preferred form for making modifications,
      including but not limited to software source code, documentation
      source, and configuration files.

      "Object" form shall mean any form resulting from mechanical
      transformation or translation of a Source form, including but
      not limited to compiled object code, generated documentation,
      and conversions to other media types.

      "Work" shall mean the work of authorship, whether in Source or
      Object form, made available under the License, as indicated by a
      copyright notice that is included in or attached to the work
      (an example is provided in the Appendix below).

      "Derivative Works" shall mean any work, whether in Source or Object
      form, that is based on (or derived from) the Work and for which the
      editorial revisions, annotations, elaborations, or other modifications
      represent, as a whole, an original work of authorship. For the purposes
      of this License, Derivative Works shall not include works that remain
      separable from, or merely link (or bind by name) to the interfaces of,
      the Work and Derivative Works thereof.

      "Contribution" shall mean any work of authorship, including
      the original version of the Work and any modifications or additions
      to that Work or Derivative Works thereof, that is intentionally
      submitted to the Licensor for inclusion in the Work by the copyright
      owner or by an individual or Legal Entity authorized to submit on behalf
      of the copyright owner. For the purposes of this definition, "submitted"
      means any form of electronic, verbal, or written communication sent
      to the Licensor or its representatives, including but not limited to
      communication on electronic mailing lists, source code control systems,
      and issue tracking systems that are managed by, or on behalf of, the
      Licensor for the purpose of discussing and improving the Work, but
      excluding communication that is conspicuously marked or otherwise
      designated in writing by the copyright owner as "Not a Contribution."

      "Contributor" shall mean Licensor and any individual or Legal Entity
      on behalf of whom a Contribution has been received by Licensor and
      subsequently incorporated within the Work.

   2. Grant of Copyright License. Subject to the terms and conditions of
      this License, each Contributor hereby grants to You a perpetual,
      worldwide, non-exclusive, no-charge, royalty-free, irrevocable
      copyright license to reproduce, prepare Derivative Works of,
      publicly display, publicly perform, sublicense, and distribute the
      Work and such Derivative Works in Source or Object form.

   3. Grant of Patent License. Subject to the terms and conditions of
      this License, each Contributor hereby grants to You a perpetual,
      worldwide, non-exclusive, no-charge, royalty-free, irrevocable
      (except as stated in this section) patent license to make, have made,
      use, offer to sell, sell, import, and otherwise transfer the Work,
      where such license applies only to those patent claims licensable
      by such Contributor that are necessarily infringed by their
      Contribution(s) alone or by combination of their Contribution(s)
      with the Work to which such Contribution(s) was submitted. If You
      institute patent litigation against any entity (including a
      cross-claim or counterclaim in a lawsuit) alleging that the Work
      or a Contribution incorporated within the Work constitutes direct
      or contributory patent infringement, then any patent licenses
      granted to You under this License for that Work shall terminate
      as of the date such litigation is filed.

   4. Redistribution. You may reproduce and distribute copies of the
      Work or Derivative Works thereof in any medium, with or without
      modifications, and in Source or Object form, provided that You
      meet the following conditions:

      (a) You must give any other recipients of the Work or
          Derivative Works a copy of this License; and

      (b) You must cause any modified files to carry prominent notices
          stating that You changed the files; and

      (c) You must retain, in the Source form of any Derivative Works
          that You distribute, all copyright, patent, trademark, and
          attribution notices from the Source form of the Work,
          excluding those notices that do not pertain to any part of
          the Derivative Works; and

      (d) If the Work includes a "NOTICE" text file as part of its
          distribution, then any Derivative Works that You distribute must
          include a readable copy of the attribution notices contained
          within such NOTICE file, excluding those notices that do not
          pertain to any part of the Derivative Works, in at least one
          of the following places: within a NOTICE text file distributed
          as part of the Derivative Works; within the Source form or
          documentation, if provided along with the Derivative Works; or,
          within a display generated by the Derivative Works, if and
          wherever such third-party notices normally appear. The contents
          of the NOTICE file are for informational purposes only and
          do not modify the License. You may add Your own attribution
          notices within Derivative Works that You distribute, alongside
          or as an addendum to the NOTICE text from the Work, provided
          that such additional attribution notices cannot be construed
          as modifying the License.

      You may add Your own copyright statement to Your modifications and
      may provide additional or different license terms and conditions
      for use, reproduction, or distribution of Your modifications, or
      for any such Derivative Works as a whole, provided Your use,
      reproduction, and distribution of the Work otherwise complies with
      the conditions stated in this License.

   5. Submission of Contributions. Unless You explicitly state otherwise,
      any Contribution intentionally submitted for inclusion in the Work
      by You to the Licensor shall be under the terms and conditions of
      this License, without any additional terms or conditions.
      Notwithstanding the above, nothing herein shall supersede or modify
      the terms of any separate license agreement you may have executed
      with Licensor regarding such Contributions.

   6. Trademarks. This License does not grant permission to use the trade
      names, trademarks, service marks, or product names of the Licensor,
      except as required for reasonable and customary use in describing the
      origin of the Work and reproducing the content of the NOTICE file.

   7. Disclaimer of Warranty. Unless required by applicable law or
      agreed to in writing, Licensor provides the Work (and each
      Contributor provides its Contributions) on an "AS IS" BASIS,
      WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or
      implied, including, without limitation, any warranties or conditions
      of TITLE, NON-INFRINGEMENT, MERCHANTABILITY, or FITNESS FOR A
      PARTICULAR PURPOSE. You are solely responsible for determining the
      appropriateness of using or redistributing the Work and assume any
      risks associated with Your exercise of permissions under this License.

   8. Limitation of Liability. In no event and under no legal theory,
      whether in tort (including negligence), contract, or otherwise,
      unless required by applicable law (such as deliberate and grossly
      negligent acts) or agreed to in writing, shall any Contributor be
      liable to You for damages, including any direct, indirect, special,
      incidental, or consequential damages of any character arising as a
      result of this License or out of the use or inability to use the
      Work (including but not limited to damages for loss of goodwill,
      work stoppage, computer failure or malfunction, or any and all
      other commercial damages or losses), even if such Contributor
      has been advised of the possibility of such damages.

   9. Accepting Warranty or Additional Liability. While redistributing
      the Work or Derivative Works thereof, You may choose to offer,
      and charge a fee for, acceptance of support, warranty, indemnity,
      or other liability obligations and/or rights consistent with this
      License. However, in accepting such obligations, You may act only
      on Your own behalf and on Your sole responsibility, not on behalf
      of any other Contributor, and only if You agree to indemnify,
      defend, and hold each Contributor harmless for any liability
      incurred by, or claims asserted against, such Contributor by reason
      of your accepting any such warranty or additional liability.

   END OF TERMS AND CONDITIONS

---

MIT License

Copyright (c) 2024-2026 Model Context Protocol a Series of LF Projects, LLC.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

---

Creative Commons Attribution 4.0 International (CC-BY-4.0)

Documentation in this project (excluding specifications) is licensed under
CC-BY-4.0. See https://creativecommons.org/licenses/by/4.0/legalcode for
the full license text.
```

Its `THIRD-PARTY-NOTICES.txt` at the same commit, in full:

```text
The MCP C# SDK uses third-party libraries or other resources that may be
distributed under licenses different than the MCP C# SDK software.

In the event that we accidentally failed to list a required notice, please
bring it to our attention. Post an issue or email us:

           dotnet@microsoft.com

The attached notices are provided for information only.

License notice for mcpdotnet
----------------------------

MIT License

Copyright (c) 2024 Peder Holdgaard Pedersen

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

License notice for Polyfills
----------------------------------

The MIT License (MIT)

Copyright (c) .NET Foundation and Contributors

All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

License notice for URI Template Tests
-------------------------------------

Copyright 2011- The Authors

Licensed under the Apache License, Version 2.0 (the "License");
you may not use this file except in compliance with the License.
You may obtain a copy of the License at

    http://www.apache.org/licenses/LICENSE-2.0

Unless required by applicable law or agreed to in writing, software
distributed under the License is distributed on an "AS IS" BASIS,
WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
See the License for the specific language governing permissions and
limitations under the License.
```
