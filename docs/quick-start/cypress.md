# Quick start: Cypress in TypeScript

Stories on Cypress, in an npm project, with no .NET anywhere. You need Node.js 20 or later, on Windows,
macOS or Linux. `cueline init` sets up Playwright Test projects only, so a Cypress project gets its three
files by hand: the plugin in `cypress.config.ts`, `cueline.json`, and the story.

```
npm init -y
npm i -D cypress typescript @cueline/cli @cueline/e2e
```

`cypress.config.ts`: the plugin hands Cueline's settings to the specs, sizes the window and writes the
contract's files from what the spec sends it.

```ts
import { defineConfig } from 'cypress';
import { cueline } from '@cueline/e2e/cypress/plugin';

export default defineConfig({
  e2e: {
    baseUrl: 'http://localhost:4200',
    supportFile: false,
    setupNodeEvents: (on, config) => cueline(on, config),
  },
});
```

`cueline.json`: the languages, who reads them, the picture, and the command that plays the stories.
`--no-runner-ui` keeps Cypress's command log out of the picture.

```json
{
  "$schema": "https://cueline.maybesolutions.com/docs/schema/cueline.schema.json",
  "languages": ["en"],
  "voices": { "en": { "engine": "piper", "voice": "en_US-ljspeech-high" } },
  "capture": { "width": 1280, "height": 720 },
  "test": { "command": "npx cypress run --no-runner-ui" }
}
```

`cypress/e2e/how-to-get-started.cy.ts`: the story, on your own application at `baseUrl`. An action
queues `cy` commands, as every Cypress test does; the camera takes a selector, or a function that finds
the element with `cy`.

```ts
import { story, Step } from '@cueline/e2e/cypress';

const searchBox = () => cy.get('#search').first();

story('HowToGetStarted', { url: '/' }, ({ camera }) => [
  Step.do(() => camera.type(searchBox, 'Blue mug{enter}'))
    .chapter('en', 'How to get started')
    .cue('en', 'Type what you are looking for into the search box, and press Enter.'),

  Step.do(() => cy.get('h1').should('contain', 'Blue mug'))
    .cue('en', 'The product opens.'),
]);
```

Then, once per machine, ffmpeg and the voice, and the film:

```
npx --no-install cueline install ffmpeg        # once per machine
npx --no-install cueline install piper         # the free voice, no account
npx --no-install cueline doctor                # what is still missing, and the command that fixes it
npx --no-install cueline render how-to-get-started
```

`npx cypress run` still runs the spec as an ordinary test, drawing nothing. A film is recorded in
Electron, Cypress's default browser: Chrome and Edge record the whole window with the application
scaled inside it, and the plugin refuses them for a filmed run.

## Then

- The camera, the plugin's options and what Cypress does not have yet:
  [Cypress](../typescript/README.md#cypress),
  [what is the same as in .NET](../typescript/README.md#what-is-the-same-as-in-net-and-what-is-not-yet).
- A story's line and its own settings: [`cueline.json` for TypeScript](../typescript/README.md#cuelinejson).
