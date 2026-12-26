# Quick start: Playwright Test in TypeScript

Stories on Playwright Test, in an npm project, with no .NET anywhere. You need Node.js 20 or later, on
Windows, macOS or Linux.

```
npm init playwright@latest
npm i -D @cueline/cli @cueline/e2e
npx --no-install cueline init --start http://localhost:3000 --yes   # your application's address
npx playwright install chromium   # the Chromium build this project's Playwright drives
npx --no-install cueline install ffmpeg        # once per machine
npx --no-install cueline install piper         # the free voice, no account
npx --no-install cueline doctor                # what is still missing, and the command that fixes it
npx --no-install cueline render how-to-get-started
```

`npm init playwright` makes the Playwright Test project (in an existing one, skip it). `@cueline/cli` is
the `cueline` command: a launcher that runs the standalone program of the platform, which npm installs
with it. `cueline init` finds `@playwright/test` in `package.json` and adds Cueline beside the tests:
`cueline.json` with `"test": { "command": "npx playwright test" }` and `"url"` set to the address given,
the `.cueline/` folder and a first story where `playwright.config` looks for tests. `package.json` is
never changed by it.

The first story opens your application at `"url"` and checks that the page has loaded; add a step for
each thing a person does:

```ts
story(test, 'HowToGetStarted', {}, stage => [
  Step.still()
    .chapter('en', 'How to get started')
    .cue('en', 'This is the page the story is about.'),

  Step.do(() => expect(stage.page.locator('body')).toBeVisible())
    .cue('en', 'Each step does one thing, with one sentence over it.'),
]);
```

`npx playwright test` still runs it as an ordinary test, at test speed, drawing nothing;
`cueline render` plays the same test to film it.

## Then

- `story`, the stage, the camera and the options: [Playwright Test](../typescript/README.md#playwright-test).
- Without `--start`, the `"url"` line in `cueline.json` is written commented out: set it before the first film.
- In GitHub Actions: [the cueline action](../typescript/README.md#github-actions).
