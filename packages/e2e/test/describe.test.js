// A described run through each runner's own `story(...)`, as `cueline render` starts it (CUELINE_DESCRIBE):
// the Atlas fixture story has to write test/conformance/cases/01-reading-an-entry/steps.json byte for
// byte, as its .NET twin does. No browser is needed to describe, so each runner is handed a stand-in for
// its test function — and Cypress for `cy.task`, answered by the plugin's own tasks.
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');

const fixture = require('./fixtures/atlas/reading-an-entry.js');

const project = path.join(__dirname, 'fixtures', 'atlas');
const expected = path.join(__dirname, '..', '..', '..', 'test', 'conformance', 'cases', '01-reading-an-entry', 'steps.json');

/** Runs `work` with the variables of a described run of the story in a fresh folder, and returns the steps.json it wrote. */
async function described(work) {
  const folder = fs.mkdtempSync(path.join(os.tmpdir(), 'cueline-describe-'));
  const variables = {
    CUELINE_DESCRIBE: '1',
    CUELINE_STORY: 'reading-an-entry',
    CUELINE_WORK: folder,
    CUELINE_OUT: folder,
    CUELINE_PROJECT: project,
  };
  const before = { ...process.env };
  Object.assign(process.env, variables);

  try {
    await work(variables);
    return fs.readFileSync(path.join(folder, 'steps.json'), 'utf8');
  } finally {
    process.env = before;
    fs.rmSync(folder, { recursive: true, force: true });
  }
}

// Why: Playwright Test's runner is the one most TypeScript projects film with; its described story is what
// the command line narrates and cuts, so it has to be the very file the .NET SDK writes for the same story.
// This test must not be changed without the owner's consent.
test('a Playwright story describes itself into the conformance case', async () => {
  const { story } = require('../dist/playwright/index.js');

  const written = await described(async () => {
    const registered = [];
    const testFunction = (name, body) => registered.push({ name, body });
    fixture.playwright(story, testFunction);

    assert.deepEqual(registered.map(r => r.name), ['reading-an-entry']);
    await registered[0].body({}, { project: { use: {} } });
  });

  assert.equal(written, fs.readFileSync(expected, 'utf8'));
});

// Why: the Cypress runner reads the story in the browser and writes through the plugin's tasks in Node;
// both halves together have to give the same file as Playwright Test and the .NET SDK.
// This test must not be changed without the owner's consent.
test('a Cypress story describes itself into the conformance case through the plugin', async () => {
  const { cueline } = require('../dist/cypress/plugin.js');
  const { story } = require('../dist/cypress/index.js');

  const written = await described(async variables => {
    const tasks = {};
    const config = { env: {}, expose: {} };
    cueline((event, handlers) => event === 'task' && Object.assign(tasks, handlers), config);

    const chain = value => ({ then: next => next(value) });
    global.Cypress = { expose: name => config.expose[name] ?? variables[name] };
    global.cy = { task: (name, argument) => chain(tasks[name](argument)) };
    global.it = (name, body) => {
      assert.equal(name, 'reading-an-entry');
      body();
    };

    try {
      fixture.cypress(story);
    } finally {
      delete global.Cypress;
      delete global.cy;
      delete global.it;
    }
  });

  assert.equal(written, fs.readFileSync(expected, 'utf8'));
});
