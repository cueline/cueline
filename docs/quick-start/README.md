# Quick starts

A first film in a few commands, for every thread and test framework. Each quick start makes a new
project with a first story on your own application: give its address or program to `cueline init`
with `--start`, or set it before the first film, then add a step for each thing a person does. Not
sure which one is yours: [Which thread to use](../choose-a-thread.md).

| Thread | xUnit v3 | NUnit | MSTest |
|---|---|---|---|
| Playwright (C#) | [Playwright + xUnit](playwright.md#xunit-v3) | [Playwright + NUnit](playwright.md#nunit) | [Playwright + MSTest](playwright.md#mstest) |
| Selenium (C#) | [Selenium + xUnit](selenium.md#xunit-v3) | [Selenium + NUnit](selenium.md#nunit) | [Selenium + MSTest](selenium.md#mstest) |
| Windows desktop (C#) | [Desktop + xUnit](desktop.md#xunit-v3) | [Desktop + NUnit](desktop.md#nunit) | [Desktop + MSTest](desktop.md#mstest) |

| Thread | Test runner |
|---|---|
| TypeScript | [Playwright Test](playwright-test.md) · [Cypress](cypress.md) |

Every quick start ends the same way: `cueline render` says the story, records it and cuts a film per
language into `artifacts/films`, with its subtitles, chapters, description, a written guide and a still
of every step. A second render of the same story costs no narration: what was said is cached.

**What every machine needs:** ffmpeg (`cueline install ffmpeg`) and a voice. The quick starts use
Piper, the default: free, offline and with no account (`cueline install piper`; on macOS,
[step by step](../narration.md#piper-on-macos)). The other voices, and what to check before publishing, are
in [Narration](../narration.md#voices). `cueline doctor` names whatever is still missing, with the
command that fixes it. On a fresh machine, a coding agent can do all of it:
[one prompt to paste](../install/README.md). Piper asks before it downloads anything. Cueline Voice, on Windows with an NVIDIA card:
[Narration](../narration.md#cueline-voice).

**Tests you already have?** Run `cueline init` in the test project's folder instead of making a new
one: it adds Cueline to the project and shows every change first
([Add Cueline to tests you already have](../getting-started.md#add-cueline-to-tests-you-already-have)).
