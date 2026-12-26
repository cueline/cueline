# @cueline/e2e

Narrated films, subtitles and a written guide from **Playwright Test** and **Cypress** end-to-end tests,
with no .NET in the project: Cueline's [recording contract](https://cueline.maybesolutions.com/docs/contract/) for TypeScript.

```ts
import { test } from '@playwright/test';
import { story, Step } from '@cueline/e2e/playwright';

story(test, 'AddingToThePackingList', { url: '/' }, ({ page, camera }) => [
  Step.do(() => camera.type(page.getByLabel('What to pack'), 'Sunscreen'))
    .cue('en', 'Type what to pack into the field at the top.')
    .cue('pl', 'Wpisz, co spakować, w pole na górze.'),
]);
```

```
npx playwright test                              # still a test
npx --no-install cueline render adding-to-the-packing-list   # a film, through "test.command" in cueline.json
```

| Entry point | For |
|---|---|
| `@cueline/e2e/playwright` | stories on Playwright Test |
| `@cueline/e2e/cypress` | stories on Cypress (in the spec) |
| `@cueline/e2e/cypress/plugin` | `cueline(on, config)` in `setupNodeEvents` |
| `@cueline/e2e` | the story model alone |

## What the film is about

`description` in a story's options says it in a sentence or two, as plain text: one text for every
language, or one per language. `cueline render` writes it beside each film as
`<story>-<language>.description.txt` and into the film's manifest; a language without one gets the first
paragraph of its narration.

```ts
story(test, 'HowToAddACustomer', { url: '/', description: { en: 'How to add a customer.', pl: 'Jak dodać klienta.' } }, stage => [
  /* steps */
]);
```

## Covering data, and when a step fails

What must not reach the film — an e-mail address, a token, a customer's name — is covered in the page
itself before a frame is recorded: `.redact(...)` on a step, `Redaction`, `look.redact` in `cueline.json`
([Covering data](https://cueline.maybesolutions.com/docs/typescript/#covering-data-redact)). A measured, filmed
or frames-only run that stops on a step writes `failure.json` and `failure.png` for `cueline render` and
`cueline mcp` ([When a step fails](https://cueline.maybesolutions.com/docs/typescript/#when-a-step-fails-failurejson)).

## Not yet

- **A marked word** (`[[at:name|words]]` in a cue with `.At()` in .NET; `voice.json` `steps[].marks`):
  refused when the story is read. Word timings and word-by-word subtitles need nothing from the tests and
  work as they are.
- **Cypress**: a second take (`newTake`), insets photographed during the run, covering data. Cypress
  queues its commands, so nothing can look for a `cy` element again while a step plays, as a located
  element has to be; a filmed or frames-only Cypress run of a story that asks to cover anything
  (`.redact` or `look.redact`) stops before it films. Record such a story with Playwright Test.

Everything else — the Cypress setup, what is the same as in .NET and what is not yet, conformance and the
GitHub Action — is in [Cueline for TypeScript](https://cueline.maybesolutions.com/docs/typescript/).

Published to npmjs.com by Cueline's release workflow with every Cueline release. Licence: MIT, like the
rest of Cueline.
