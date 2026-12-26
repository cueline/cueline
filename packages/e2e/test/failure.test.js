// Unit tests of failure.json — where a run stopped — against the built package (npm run build first).
// The file is the .NET SDK's FailureDocument, field for field, so cueline mcp reads it the same way
// whichever SDK wrote it.
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');

const { Step, Story } = require('../dist/index.js');
const { failureJson, locatorIn, sourceOf, reportsFailure } = require('../dist/core/failure.js');

// Why: an agent fixing a story needs what the step waited for. Playwright names it in the call log's
// "waiting for" line, and an expect names it on its Locator line; anything else names none.
test('the locator is read from the call log, or from the locator the message names', () => {
  assert.equal(
    locatorIn("Timeout 2000ms exceeded.\nCall log:\n  - waiting for getByRole('button', { name: 'Publish' })\n"),
    "getByRole('button', { name: 'Publish' })",
  );
  assert.equal(
    locatorIn("expect(locator).toBeVisible() failed\n\nLocator: getByTestId('email')\nExpected: visible"),
    "getByTestId('email')",
  );
  assert.equal(locatorIn('Something else went wrong.'), undefined);
});

// Why: the source lines are where a fix goes — the story and its page objects — so Cueline's own,
// other packages' and Node's frames are left out, nearest first, at most five.
test('the source is the project\'s own lines, nearest first', () => {
  const error = new Error('boom');
  error.stack = [
    'Error: boom',
    '    at Run.playStep (C:\\work\\node_modules\\@cueline\\e2e\\dist\\playwright\\index.js:310:11)',
    '    at CustomersPage.open (C:\\work\\tests\\pages\\customers-page.ts:12:5)',
    '    at C:\\work\\tests\\adding-a-customer.spec.ts:7:30',
    '    at CustomersPage.open (C:\\work\\tests\\pages\\customers-page.ts:12:5)',
    '    at process.processTicksAndRejections (node:internal/process/task_queues:105:5)',
    '    at file:///home/ci/work/tests/history.spec.ts:4:9',
    '    at file:///C:/work/tests/history.spec.ts:4:9',
  ].join('\n');

  assert.deepEqual(sourceOf(error), [
    'C:\\work\\tests\\pages\\customers-page.ts:12',
    'C:\\work\\tests\\adding-a-customer.spec.ts:7',
    '/home/ci/work/tests/history.spec.ts:4',
    'C:/work/tests/history.spec.ts:4',
  ]);
  assert.deepEqual(sourceOf('not an error'), []);
});

// Why: the file is the .NET SDK's FailureDocument, so cueline mcp's render and read_report show a
// TypeScript failure as they show a .NET one: the step as the guide numbers it, its place in the list,
// its cue per language, the error, the locator, the source and the screenshot.
test('failure.json says which step stopped, what it says and what it waited for', () => {
  const off = Step.offCamera(() => undefined);
  const still = Step.still().cue('en', 'Notes can be published.');
  const click = Step.do(() => undefined).cue('en', 'Click', 'Publish.').cue('pl', 'Kliknij Opublikuj.');
  new Story('Publishing a note', {}, [off, still, click]);

  const error = new Error("Timeout 2000ms exceeded.\nCall log:\n  - waiting for getByRole('button', { name: 'Publish' })");
  error.name = 'TimeoutError';

  const json = JSON.parse(failureJson(error, 'publishing-a-note', 'pl', 'frames', { n: 2, position: 3, step: click }, error.message, 'failure.png'));

  assert.deepEqual(Object.keys(json), [
    'cueline', 'slug', 'language', 'run', 'step', 'position', 'kind', 'cue', 'exception', 'message', 'locator', 'source', 'screenshot',
  ]);
  assert.equal(json.cueline, '0.1');
  assert.equal(json.step, 2);
  assert.equal(json.position, 3);
  assert.equal(json.kind, 'action');
  assert.deepEqual(json.cue, { en: 'Click Publish.', pl: 'Kliknij Opublikuj.' });
  assert.equal(json.exception, 'TimeoutError');
  assert.equal(json.locator, "getByRole('button', { name: 'Publish' })");
  assert.equal(json.screenshot, 'failure.png');

  const offCamera = JSON.parse(failureJson(new Error('x'.repeat(5000)), 'publishing-a-note', undefined, 'record', { n: undefined, position: 1, step: off }, 'x'.repeat(5000), undefined));
  assert.equal(offCamera.kind, 'off-camera');
  assert.ok(!('step' in offCamera) && !('language' in offCamera) && !('screenshot' in offCamera) && !('locator' in offCamera));
  assert.equal(offCamera.message.length, 4002, 'a long message is cut, with an ellipsis');

  const outside = JSON.parse(failureJson(new TypeError('no browser'), 'publishing-a-note', undefined, 'measure', undefined, 'no browser', undefined));
  assert.equal(outside.kind, 'unknown');
  assert.equal(outside.position, 0);
  assert.deepEqual(outside.cue, {});
});

// Why: only a run the command line asked for leaves the file; a plain test run's failure is the
// test runner's to report, and nobody is waiting for the file.
test('only a measured, filmed or frames-only run reports a failure', () => {
  assert.deepEqual(['plain', 'describe', 'list', 'measure', 'record', 'frames'].filter(reportsFailure), ['measure', 'record', 'frames']);
});

// Why: the Playwright run itself writes the file, with a screenshot of the page as the step left it,
// lets the step's own error reach Playwright Test, and removes what an earlier run reported.
test('a Playwright run that stops on a step writes failure.json and failure.png into CUELINE_OUT', async () => {
  const folder = fs.mkdtempSync(path.join(os.tmpdir(), 'cueline-failure-'));
  const out = path.join(folder, 'en');
  const names = ['CUELINE_MEASURE', 'CUELINE_STORY', 'CUELINE_LANG', 'CUELINE_WORK', 'CUELINE_OUT', 'CUELINE_PROJECT'];
  const saved = Object.fromEntries(names.map(n => [n, process.env[n]]));

  Object.assign(process.env, {
    CUELINE_MEASURE: '1', CUELINE_STORY: 'publishing-a-note', CUELINE_LANG: 'en', CUELINE_WORK: folder, CUELINE_OUT: out, CUELINE_PROJECT: folder,
  });

  try {
    fs.mkdirSync(out, { recursive: true });
    fs.writeFileSync(path.join(out, 'failure.png'), 'from an earlier run');

    const thrown = new Error("Timeout 2000ms exceeded.\nCall log:\n  - waiting for getByRole('button', { name: 'Publish' })");
    thrown.name = 'TimeoutError';

    const registered = [];
    const { story } = require('../dist/playwright/index.js');

    story((name, body) => registered.push(body), 'Publishing a note', { url: 'about:blank' }, () => [
      Step.offCamera(() => undefined),
      Step.do(() => undefined).cue('en', 'Open the note.'),
      Step.do(() => { throw thrown; }).cue('en', 'Click Publish.'),
    ]);

    assert.equal(registered.length, 1);

    const caught = await registered[0]({ browser: fakeBrowser() }, fakeTestInfo()).then(() => undefined, e => e);

    assert.equal(caught, thrown, 'the step\'s own error reaches the test runner');

    const failure = JSON.parse(fs.readFileSync(path.join(out, 'failure.json'), 'utf8'));
    assert.equal(failure.slug, 'publishing-a-note');
    assert.equal(failure.language, 'en');
    assert.equal(failure.run, 'measure');
    assert.equal(failure.step, 2);
    assert.equal(failure.position, 3);
    assert.deepEqual(failure.cue, { en: 'Click Publish.' });
    assert.equal(failure.exception, 'TimeoutError');
    assert.ok(!failure.message.includes('(cueline: '), 'the message as thrown, without where Cueline says it was');
    assert.equal(failure.locator, "getByRole('button', { name: 'Publish' })");
    assert.ok(failure.source.some(s => s.includes('failure.test.js')), failure.source.join(', '));
    assert.equal(failure.screenshot, 'failure.png');
    assert.equal(fs.readFileSync(path.join(out, 'failure.png'), 'utf8'), 'the page');
  } finally {
    for (const n of names) if (saved[n] === undefined) delete process.env[n]; else process.env[n] = saved[n];
    fs.rmSync(folder, { recursive: true, force: true });
  }
});

/** A browser with just enough of Playwright's surface for a measured run of steps that touch nothing. */
function fakeBrowser() {
  const page = {
    isClosed: () => false,
    goto: async () => undefined,
    evaluate: async () => undefined,
    video: () => null,
    context: () => context,
    screenshot: async ({ path: file }) => fs.writeFileSync(file, 'the page'),
  };
  const context = {
    addInitScript: async () => undefined,
    newPage: async () => page,
    close: async () => undefined,
  };
  return { newContext: async () => context };
}

function fakeTestInfo() {
  return { setTimeout: () => undefined, project: { use: {} } };
}

// Why: the source lines of failure.json are sent on, and a path into a home folder names its owner.
// This test must not be changed without the owner's consent.
test('failure.json hides the account name in its source lines', () => {
  const error = new Error('boom');
  error.stack = [
    'Error: boom',
    '    at C:\\Users\\jkowalski\\work\\a.spec.ts:1:2',
    '    at file:///C:/Users/jkowalski/work/b.spec.ts:3:4',
    '    at /Users/jkowalski/work/c.spec.ts:5:6',
    '    at file:///home/jkowalski/work/d.spec.ts:7:8',
    '    at /home/runner/work/e.spec.ts:9:1',
  ].join('\n');

  const { source } = JSON.parse(failureJson(error, 'a-story', 'en', 'frames', undefined, 'boom', undefined));

  assert.deepEqual(source, [
    'C:\\Users\\[hidden]\\work\\a.spec.ts:1',
    'C:/Users/[hidden]/work/b.spec.ts:3',
    '/Users/[hidden]/work/c.spec.ts:5',
    '/home/[hidden]/work/d.spec.ts:7',
    '/home/runner/work/e.spec.ts:9',
  ]);
});
