# Which thread to use

A **thread** is the way your tests drive the application: Playwright, Selenium or the Windows desktop
in C#, or TypeScript on Playwright Test or Cypress. Every thread writes the same
[recording contract](contract/README.md) and is rendered by the same `cueline`, so the films, the
subtitles and the guide are the same whichever you pick. Pick the one your tests are already written in.

![The threads and the test frameworks each one supports](diagrams/matrix.svg)

## Decide in three questions

1. **Do the tests exist already?** Use their language, driver and test framework. `cueline init` in
   their folder finds the framework and adds the matching adapter
   ([Add Cueline to tests you already have](getting-started.md#add-cueline-to-tests-you-already-have)).
2. **Starting from nothing, C# or TypeScript?** The team's language decides. TypeScript needs only
   Node.js: no .NET on the machine or in CI. C# has every feature; TypeScript has the steps and the
   film, and a few things are still missing, more of them on Cypress than on Playwright Test
   ([what is not there yet](typescript/README.md#what-is-the-same-as-in-net-and-what-is-not-yet)).
3. **A web application or a Windows program?** A Windows program is filmed from the screen through UI
   Automation, in C# only ([Recording a Windows desktop](desktop.md)). A web application can use any
   other thread.

## The threads side by side

| Thread | Drives | Install | Test frameworks | Renderer |
|---|---|---|---|---|
| Playwright (C#) | Playwright's own Chromium build | `Cueline.Playwright.XUnit`, `.NUnit` or `.MSTest` | xUnit v3, NUnit, MSTest | `Cueline.Cli` (.NET tool) |
| Selenium (C#) | the Chrome (or Edge) on the machine; Selenium Manager fetches the driver | `Cueline.Selenium.XUnit`, `.NUnit` or `.MSTest` | xUnit v3, NUnit, MSTest | `Cueline.Cli` (.NET tool) |
| Windows desktop (C#) | a Windows program, through UI Automation, filmed from the screen | `Cueline.Desktop.XUnit`, `.NUnit` or `.MSTest` | xUnit v3, NUnit, MSTest | `Cueline.Cli` (.NET tool) |
| TypeScript | Playwright Test's Chromium, or Cypress's Electron | npm `@cueline/e2e` | Playwright Test, Cypress | npm `@cueline/cli` (no .NET) |

**Playwright or Selenium in C#?** Playwright, unless the suite is on Selenium already. Both make the same
films from the same stories (the conformance cases hold them to the same `steps.json`), but Playwright
brings its own browser build, so every machine records the same picture; Selenium uses the browser
installed on the machine ([Selenium WebDriver](selenium.md)).

**Playwright Test or Cypress?** Whichever the suite uses. A film from Cypress is recorded in Electron,
Cypress's default browser ([Cypress](typescript/README.md#cypress)).

**xUnit, NUnit or MSTest?** Whichever the project uses; a new project made by `cueline init` is on xUnit v3
unless you say `--framework nunit` or `--framework mstest`. The story is the same code in all three; only
the attribute on the class differs (`[TestFixture]` for NUnit, `[TestClass]` for MSTest).

## Next

The [quick start of your pair](quick-start/README.md) makes a first film in a few commands. Which package
brings which, with their versions: [Packages and versions](https://cueline.maybesolutions.com/docs/architecture/).
