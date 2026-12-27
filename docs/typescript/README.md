# Cueline for TypeScript: Playwright Test and Cypress

`@cueline/e2e` turns the end-to-end tests an Angular, React or Vue application already has — on
Playwright Test or on Cypress — into narrated films, subtitles and a written guide. The tests stay tests:
each line is wrapped in a step with what is said over it, and `npx playwright test` or `cypress run` still
runs it as an ordinary test, at test speed, drawing nothing. `cueline render` runs the same test through
the [recording contract](../contract/README.md) to describe it, measure it and film it, and then says it,
cuts it and writes the guide. No .NET anywhere in the project: the renderer is `cueline` from npm
(`@cueline/cli`), the standalone program installed into the project like any other dev dependency.

The same page is served at <https://cueline.maybesolutions.com/docs/typescript/>.

## Installing: `npm i -D @cueline/cli @cueline/e2e`

```
npm i -D @cueline/cli @cueline/e2e
npx --no-install cueline init
npx --no-install cueline doctor
npx --no-install cueline render how-to-get-started
```

`@cueline/e2e` is what the stories import; `@cueline/cli` is the `cueline` command. It is a small launcher
with no dependencies of its own: the program is in one package per platform — `@cueline/cli-win32-x64`,
`-linux-x64`, `-darwin-arm64`, `-darwin-x64` — which npm installs as an optional dependency for the machine
it runs on, as it does for esbuild. Nothing is downloaded when it is installed or run, so a mirror of
npmjs.com is enough. Arguments, input, output and the exit code are the program's own. When npm
left the platform package out (`--omit=optional`, or a `package-lock.json` made on another platform),
`npx --no-install cueline` names the package to install. Every package of a release has Cueline's version: install
`@cueline/cli` and `@cueline/e2e` of the same one.

Run through npx, `cueline` names its own commands the same way: the `Next` that `init` prints and the fixes
`doctor` names say `npx --no-install cueline doctor`, not `cueline doctor`, which is not on the PATH. Elsewhere on this
page `cueline …` stands for `npx --no-install cueline …`.

The other way, with nothing in `node_modules`: the same standalone `cueline` is attached to every
GitHub Release, one archive per platform, to unpack anywhere on the PATH.

The packages are on npmjs.com. To try a change to `@cueline/e2e` itself, depend on the folder instead:
`"@cueline/e2e": "file:<this repository>/packages/e2e"`, built with `npm ci && npm run build`.

## Starting: `cueline init` and `cueline doctor`

In an npm project on Playwright Test — `npm init playwright`, or `npm init -y` and
`npm i -D @playwright/test @cueline/cli @cueline/e2e` — `npx --no-install cueline init` finds `@playwright/test` in `package.json` and
adds Cueline beside the tests instead of writing a .NET project. It asks what it asks when Cueline is added
to an existing .NET test project (languages and voices, the look, the picture, where films go, the cache,
whether to add an example) and every question has the same flag; `--framework` and `--target desktop` are
refused, since neither means anything here. It writes:

```
package.json is a Playwright Test project: Cueline is added beside its tests, and no .NET project is made.

About to add, in C:\work\shop-e2e:
  + cueline.json                         "test": { "command": "npx playwright test" }
  + .cueline/.gitignore                  keeps .cueline/cache/ out of git
  + .cueline/scripts/.gitkeep
  + .cueline/assets/.gitkeep
  + tests/how-to-get-started.spec.ts     the steps, and what is said over each
...
Next:
  npm install --save-dev @cueline/e2e   the stories' steps, camera and recording
  npx playwright install chromium       the Chromium build this project's Playwright drives
  npx --no-install cueline doctor       what this machine is still missing, and the command for each
  npx --no-install cueline render how-to-get-started
```

The first story goes in the folder `testDir` in `playwright.config` names (`tests` without one), named so its
`testMatch` finds it (`*.story.ts` → `how-to-get-started.story.ts`); it makes one check on your own page,
which `"url"` in `cueline.json` opens — the address given with `--start <address>`, or, without it, a
commented-out line to set before the first film.
`package.json` is never changed: the first `Next` line is there only when it does not name `@cueline/e2e`.
A file already there is kept, and `--dry-run` writes nothing.

`cueline doctor` in that project checks, besides the speech engines and ffmpeg:

| Line | Fix it names |
|---|---|
| `node` — Node.js on the PATH | install Node.js 20 or later |
| `test` — `"test.command"` in `cueline.json` | add `"test": { "command": "npx playwright test" }` |
| `@playwright/test`, `@cueline/e2e` in `node_modules` | `npm install` (or `npm install --save-dev @cueline/e2e` when `package.json` does not name it) |
| `browser` — the Chromium build the installed Playwright drives | `npx playwright install chromium` |

`cueline doctor --fix` runs the browser's installer after a yes, through the project's own Playwright;
the npm commands are yours to run.
`cueline install browsers` in the same project does the download on its own: it reads the Playwright in
`node_modules` (run `npm install` first) and runs that Playwright's installer, which is what
`npx playwright install chromium` runs.

## One package, two entry points

| Import | For |
|---|---|
| `@cueline/e2e/playwright` | stories on Playwright Test: `story(test, …)`, `Step`, `Inset`, the `camera` |
| `@cueline/e2e/cypress` | stories on Cypress: `story(…)`, `Step`, the `camera` (in the spec, in the browser) |
| `@cueline/e2e/cypress/plugin` | the Node half for Cypress: `cueline(on, config)` in `setupNodeEvents` |
| `@cueline/e2e` | the story model alone (`Step`, `Story`, `stepsJson`), for tools |

One package rather than three because what the conformance cases hold every SDK to — the story model
and the writer of `steps.json` — is the same code for both runners, and one version of it can never
drift from another. Playwright Test and Cypress are optional peer dependencies: a Cypress project installs
no Playwright, and the reverse. The package has no runtime dependencies of its own; it is MIT, like the
rest of Cueline.

## Playwright Test

```ts
import { expect, test } from '@playwright/test';
import { story, Step } from '@cueline/e2e/playwright';

story(test, 'AddingToThePackingList', { url: '/' }, ({ page, camera }) => [
  Step.still()
    .chapter('en', 'Adding to the packing list')
    .cue('en', 'This is the packing list for the trip to Kraków.'),

  Step.do(() => camera.type(page.getByLabel('What to pack'), 'Sunscreen'))
    .cue('en', 'Type what to pack into the field at the top.'),

  Step.do(() => camera.click(page.getByRole('button', { name: 'Add' })))
    .cue('en', 'Then press Add.'),

  Step.do(() => expect(page.getByText('Sunscreen')).toBeVisible())
    .hold(800)
    .cue('en', 'It goes to the bottom of the list.'),
]);
```

`story` registers one Playwright test, named by the story's slug (`adding-to-the-packing-list`). The
function after the options returns the steps; it receives the **stage**:

| On the stage | What it is |
|---|---|
| `page` | the page being filmed — after `newTake()`, the new one (it always points at the current page) |
| `context`, `browser` | its browser context, and the browser |
| `camera` | `pointAt`, `click`, `type`, `press`, `select` on a locator: the page travels to it, the cursor a viewer sees moves there, it is lit, and its box is written down for the close-up and the guide's picture of the control |
| `language` | the language being filmed: `CUELINE_LANG`, else the project's first language, else `en` |
| `audience` | whether anybody will watch this run (a film, a measurement, the guide's pictures) |
| `newTake()` | close this take and open a fresh browser context: new storage, new video, a new clapperboard |
| `testInfo` | Playwright's `TestInfo` |

The function runs once with **no browser** when the story is described, so everything that touches the
page belongs inside a step's action — the same rule as in .NET, for the same reason: the narration is
said before anything is recorded. Touching `page` outside an action fails with a sentence that says so.

Cueline opens its own browser context (so it can size it, record it and open a new take): the context
options of `use` in `playwright.config.ts` — `baseURL`, `locale`, `storageState`, `timezoneId` and the
like — are carried into it, and `contextOptions` in the story's options adds more. The viewport is the
project's `capture` size. Fixtures of your own are not passed to the story; build what they build inside
an off-camera step.

Options: `slug`, `order`, `skipUntilStep`, `perLanguage`, `title`, `meta`, `since`, `line` and
`settings` (as `[CuelineStory]`, `[CuelineMeta]` and `[CuelineSetting]` in .NET — see
[A story's line and its own settings](#a-storys-line-and-its-own-settings)), and `url` (a string or `language => string`; `url` in
`cueline.json` otherwise), `contextOptions`, `slateHoldMs`.

## Cypress

```ts
// cypress.config.ts
import { defineConfig } from 'cypress';
import { cueline } from '@cueline/e2e/cypress/plugin';

export default defineConfig({
  e2e: {
    baseUrl: 'http://localhost:3000',
    setupNodeEvents: (on, config) => cueline(on, config),
  },
});
```

```ts
// cypress/e2e/adding-to-the-packing-list.cy.ts
import { story, Step } from '@cueline/e2e/cypress';

story('AddingToThePackingList', { url: '/' }, ({ camera }) => [
  Step.do(() => camera.type('input[name=what]', 'Sunscreen'))
    .cue('en', 'Type what to pack into the field at the top.'),

  Step.do(() => camera.click(() => cy.contains('button', 'Add')))
    .cue('en', 'Then press Add.'),

  Step.do(() => cy.contains('li', 'Sunscreen').should('be.visible'))
    .cue('en', 'It goes to the bottom of the list.'),
]);
```

An action queues `cy` commands, as every Cypress test does; a step is over when its commands are. The
camera takes a selector or a function that finds the element with `cy`. The plugin hands the
`CUELINE_*` variables to the specs (`Cypress.expose` on Cypress 16, `Cypress.env` before it), sizes the
viewport and the window to the project's picture, turns on Cypress's own video for a filmed run, and
writes the contract's files from what the spec sends it — `timeline.json` once the spec's video is
finished, beside it in `record/`. Cypress keeps one handler per event; if your config has its own
`after:spec`, pass it as `cueline(on, config, { afterSpec })`.

A film is recorded in Cypress's default browser, **Electron**, with `--no-runner-ui` so the command log is
not in the picture: Chrome and Edge record the whole window with the application scaled inside it, and the
plugin refuses them for a filmed run. While filming, two pixels in the top left corner change on every
frame, so that Cypress writes a frame for every moment and its video keeps time with the run.

## `cueline.json`

```jsonc
{
  "languages": ["en", "pl"],
  "capture": { "width": 1280, "height": 720 },
  "test": { "command": "npx playwright test" }        // or "npx cypress run --no-runner-ui"
}
```

Only the story named in `CUELINE_STORY` registers a test, so the command needs no filter; `-g {story}`
or `--spec` narrows what is loaded in a large suite. `cueline stories` lists what the tests have.

### A story's line and its own settings

A story joins a line of films (`"lines"` in `cueline.json`) with `line`, and changes a setting for its
own films with `settings` — a dotted key, then its value — as `[CuelineStory(Line = ...)]` and
`[CuelineSetting]` do in .NET:

```ts
story(test, 'ManagingUsers', {
  line: 'admin',
  settings: { 'capture.width': 1280, 'look.highlight': 'outline', 'look.outro': null },
}, ({ page, camera }) => [ /* ... */ ]);
```

The test lays them over `cueline.json` itself, by the .NET SDK's rules: the file, then the line (or the
line marked `"default": true` for a story that names none), then the story's settings; objects are
merged key by key, a list or a value replaces what was there, and `null` switches a setting off. The
size of the picture, the address, `look.highlight`, `look.outline` and `look.scroll` are taken from the result. Both are
written into `steps.json` and `stories.json`, so `cueline` says and cuts the film with the same settings.
A variant never reaches the test: it is cut from the recording that already exists.

A value is read the way its key is (a number, `true`/`false`, JSON text for an object or a list). An
unknown key — with the one it most likely meant — a key of the whole project or line, a key set twice,
and a line that does not exist stop the story before anything is said or recorded.

Cypress opens its browser once per run, at the size of a story that names no line: a story whose line or
settings change `capture` is refused on a filmed run there. Playwright Test sizes every story's context
on its own.

```
cueline stories
cueline render adding-to-the-packing-list            # describe, speak, measure, record, cut
cueline render adding-to-the-packing-list --silent   # the same with no voice, for CI
cueline render adding-to-the-packing-list --frames-only
```

## What is the same as in .NET, and what is not yet

The steps are the .NET SDK's: `Step.do`, `Step.still`, `Step.clip`, `Step.agenda`, `Step.offCamera`
(an action, or whole parts of other stories as lists of steps), and on a step `cue`, `chapter`,
`hold`, `closeUp`, `fleeting`, `when`, `inset`, `anchor`, `since`, `redact` — with the same rules and the same
refusals. A filmed run holds up the same clapperboard, draws the same cursor and light (the .NET
package's own scripts, `src/core/Cueline/Browser`, copied in at build time) and covers data with the same
`redact.js`, marks the application as filmed
(`html[data-cueline-recording]`), waits for each sentence from `voice.json` and lets actions end with them
from `actions.json`, cuts off-camera work, and writes the boxes a step touched.

| | Playwright Test | Cypress |
|---|---|---|
| describe, list, measure, film, frames only | yes | yes |
| `newTake()` — a second take in a fresh browser | yes | not yet (one take per spec) |
| insets photographed during the run (`Inset.element`) | yes | not yet |
| insets from a file, clips, agendas | yes | yes |
| covering data: `.redact(...)`, `Redaction`, `look.redact`, `redactions.json` | yes | not yet — a film or frames-only run that asks for it stops |
| `failure.json` and `failure.png` when a step fails on a measured, filmed or frames-only run | yes | not yet — Cypress's own message only |
| a marked word: `[[at:name\|words]]` in a cue and `.At()` (`voice.json` `steps[].marks`) — refused when the story is read | not yet | not yet |
| word-by-word subtitles, word timings | yes — made by `cueline` from `voice.json`, nothing for the tests to do | yes |

## The commands that read the stories

A project played through `"test.command"` has no assembly, so every command that reads the stories asks
the tests instead: one listing run (`CUELINE_LIST`), then a describing run (`CUELINE_DESCRIBE`) per story,
whose `steps.json` carries the cues, chapters and release marks. None of them opens a browser.

```
cueline stories [--json]              every story; --json with titles, chapters and steps, for a program
cueline describe [--json]             every film: where its files go, what it says, its settings
cueline lexicon check [slug]          words in the cues a voice will likely say wrong
cueline whats-new 2.4 [--render]      one film of what is marked { since: '2.4' } or .since('2.4')
```

`whats-new` cuts the release's film out of the stories' finished films, as in .NET; `--render` renders the
marked stories first with `cueline render <slug>`.

## Covering data: `.redact(...)`

What must not reach the film — an e-mail address, a token, a customer's name — is covered in the page
itself before a single frame is recorded, by the .NET package's own `redact.js`: the film, the guide's
pictures and every inset show the cover, and none of them ever held what was under it.

```ts
import { test } from '@playwright/test';
import { story, Step, Redaction } from '@cueline/e2e/playwright';

story(test, 'ReadingYourProfile', { url: '/profile' }, ({ page }) => [
  Step.do(() => page.getByRole('link', { name: 'Profile' }).click())
    .cue('en', 'Your profile shows the address we write to.')
    .redact(() => page.getByTestId('email'))      // an element a locator finds
    .redact(Redaction.selector('[data-secret]'))  // anything matching a CSS selector
    .redact(Redaction.text('token')),             // text matching a preset or a regular expression
]);
```

- `Redaction.selector(css)`, `Redaction.text(pattern)` (presets `email`, `token`, `iban`, `card`, or a
  regular expression; fields whose value matches are covered too), `Redaction.rectangle(x, y, width, height)`
  in viewport pixels, or a function that returns a `Locator`.
- A step's cover holds from before its action to the end of the story, across `newTake()`, whether or not
  the step runs; off-camera parts pass theirs on. A located element is looked for again every 40 ms, at
  every step and before every picture; data that must not show for a single frame is better named by a
  selector or a pattern, which the page covers in the frame it paints it.
- `"look": { "redact": { "patterns": ["email"], "selectors": ["[data-secret]"], "style": "blur" } }` in
  `cueline.json` covers in every film; `style` is `box` (default) or `blur`, `color` falls back to the
  darker of `brand.colors.background` and `text`, then `#111111`.
- Only on a run whose picture leaves the browser — a film or the guide's pictures. The run writes
  `redactions.json` (how many places were covered) and `cueline render` reports it, warning when nothing
  named was found.

## When a step fails: `failure.json`

A measured, filmed or frames-only run (anything `cueline render` asks for, not `npx playwright test`) that
stops on a step writes the .NET SDK's own report of where it stopped into `CUELINE_OUT`, beside the run's
other files: `failure.json`, and `failure.png` — the page as the step left it. Both are removed when the
next run starts, so a file that is there belongs to the last run. The error itself still reaches
Playwright Test unchanged.

```json
{
  "cueline": "0.1",
  "slug": "adding-to-the-packing-list",
  "language": "en",
  "run": "frames",
  "step": 2,
  "position": 3,
  "kind": "action",
  "cue": { "en": "Then press Add." },
  "exception": "TimeoutError",
  "message": "locator.click: Timeout 5000ms exceeded.\nCall log:\n  - waiting for getByRole('button', { name: 'Add' })",
  "locator": "getByRole('button', { name: 'Add' })",
  "source": ["C:/work/web/tests/pages/packing-list.ts:18", "C:/work/web/tests/adding-to-the-packing-list.spec.ts:12"],
  "screenshot": "failure.png"
}
```

`step` is the number the guide gives the step (absent for off-camera work), `position` its place in the
list the story returns, counted from 1; `locator` is read from Playwright's `waiting for …` call log or an
`expect`'s `Locator:` line; `source` is the project's own lines from the stack, nearest first, with
Cueline's, other packages' and Node's frames left out — the .NET SDK adds the line the step's action is
written on from its debug symbols, which TypeScript has no counterpart for. `cueline render` says where
the story stopped in its error (`Step 2 failed: TimeoutError: … Waiting for: … At: … Screenshot: …`), and
the MCP tools `render` and `read_report` hand the whole file to an agent as `failure`. Cypress does not
write it yet: there the failure is Cypress's own message.

## Writing stories with an AI agent: `cueline mcp`

The MCP server works in a TypeScript project as it does in .NET, with the same tools and the same
configuration — VS Code's `.vscode/mcp.json`:

```json
{
  "servers": {
    "cueline": { "type": "stdio", "command": "cueline", "args": ["mcp"] }
  }
}
```

What is different: there is no `assembly` to name (naming one is refused) and nothing to build.

| Tool | In a TypeScript project |
|---|---|
| `list_stories` | the tests list and describe the stories (`cueline stories --json`); each with the `.ts` file whose `story(test, 'Name', ...)` makes its slug, or whose options say `slug: '...'` |
| `read_story` | that file, and the page objects it names |
| `list_page_objects` | classes whose constructor is handed the `Stage` or the `Camera` (`composition`), classes that extend a `PageObject` (`inheritance`), classes in a `pages` folder (`page`) |
| `render` | `cueline render <slug>` (`framesOnly` by default); a step that fails comes back as the structured `failure` it is in .NET — see [When a step fails](#when-a-step-fails-failurejson) |
| `read_guide`, `read_report`, `doctor`, `voices` | as in .NET |
| `lexicon_check` | `cueline lexicon check [slug]`, through the tests |

The house rules (`cueline://docs/writing-stories`), the `write_story` prompt and `cueline://docs/readme`
are the TypeScript ones: `story(...)`, `Step.do(...)`, page objects handed the `Stage`,
`stage.camera.click(...)`, `.redact(...)`.

## Conformance

The package's own tests describe the Atlas story of `test/conformance/cases/01-reading-an-entry`
through both runners, Playwright Test and Cypress, and compare the `steps.json` each writes with the
frozen one byte for byte (`packages/e2e/test/describe.test.js`). A TypeScript project's stories are held
to such files through their `test.command`, exactly as `cueline render` runs them:

```
node packages/e2e/scripts/conformance.js <project> test/conformance/cases --every-case
```

`--write <folder>` keeps what one project wrote, so a Cypress project can be held to its Playwright twin. The renderer's half — plan, subtitles, guide from
the same files — is the language-neutral path the .NET conformance suite already proves.

## In CI

### GitHub Actions

`.github/actions/cueline` installs the standalone `cueline`, ffmpeg, the project's dependencies and its
Playwright browser, restores the speech cache, renders the stories, and uploads two artifacts:
`<name>-films` (video, subtitles, chapters) and `<name>-guide` (the written guide and its pictures).

```yaml
- uses: actions/checkout@v4
- uses: actions/setup-node@v4
  with: { node-version: '24' }
- uses: cueline/cueline/.github/actions/cueline@main
  with:
    version: '2.1.1'                   # pin a release; also "latest" (the default), or "source" inside this repository
    working-directory: web             # where cueline.json is
    stories: adding-to-the-packing-list
    languages: en, pl                  # empty: every language of cueline.json
  env:
    CUELINE_AZURE_SPEECH_KEY: ${{ secrets.CUELINE_AZURE_SPEECH_KEY }}
    CUELINE_AZURE_SPEECH_REGION: ${{ vars.CUELINE_AZURE_SPEECH_REGION }}
```

The downloaded archive is checked against the `SHA256SUMS` of the same release, and a mismatch fails the
job. `silent: 'true'` makes the films without speech. The releases are public, so the default `token` works
from any repository. When `cueline.json` moves the films (`paths.films`) or the
cache (`paths.cache`, `cacheDirectory`), say so with `films-path` and `speech-cache`. It is written for
Linux, Windows and macOS runners; it has been run on Linux.
