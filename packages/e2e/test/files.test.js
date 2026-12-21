// Unit tests of the files a run reads and writes on disk (node/files), against the built package (npm run
// build first). The cases contract.test.js already covers are not repeated here.
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');

const {
  writeBytes,
  readSettings,
  readNarration,
  readActions,
  fingerprint,
  addStory,
  browserScript,
  pngSize,
} = require('../dist/node/files.js');

const made = [];

function folder() {
  const where = fs.mkdtempSync(path.join(os.tmpdir(), 'cueline-files-'));
  made.push(where);
  return where;
}

test.after(() => {
  for (const where of made) fs.rmSync(where, { recursive: true, force: true });
});

// Why: pictures (insets, stills) go into folders a fresh run has not made yet.
test('bytes are written as given, the folder made first', () => {
  const file = path.join(folder(), 'insets', 'deep', 'step-01.png');
  writeBytes(file, new Uint8Array([0x89, 0x0d, 0x0a, 0x00]));
  assert.deepEqual([...fs.readFileSync(file)], [0x89, 0x0d, 0x0a, 0x00]);
});

// Why: a project need not have cueline.json, and a test run outside cueline render has no project at all;
// both record at the defaults, with the story's own settings over them.
test('settings come from cueline.json when there is one, the defaults otherwise', () => {
  const root = folder();
  assert.equal(readSettings(undefined).width, 1920);
  assert.equal(readSettings(root).height, 1080);
  assert.equal(readSettings(root, { settings: { 'capture.width': '1280' } }).width, 1280);

  fs.writeFileSync(path.join(root, 'cueline.json'), '{ // JSONC\n "capture": { "width": 1600, "height": 900 }, }');
  const settings = readSettings(root);
  assert.equal(settings.width, 1600);
  assert.equal(settings.height, 900);
  assert.equal(readSettings(root, { settings: { 'capture.height': '720' } }).height, 720);
});

// Why: before anything was said there is no voice.json, and the story plays at its own pace; once there
// is, each step lasts at least as long as its narration in the filmed language.
test('narration is read from voice.json, and is nothing before there is one', () => {
  const work = folder();
  assert.equal(readNarration(work, 'en'), undefined);

  fs.writeFileSync(path.join(work, 'voice.json'), JSON.stringify({
    languages: { 'en-GB': { steps: [{ n: 1, ms: 800 }, { n: 2, ms: 1500 }] } },
    longestPerStep: { 1: 900, 2: 1600 },
  }));
  assert.deepEqual([...readNarration(work, 'en-gb')], [[1, 800], [2, 1500]]);
  assert.deepEqual([...readNarration(work, undefined)], [[1, 900], [2, 1600]]);
});

// Why: a measurement counts only for the steps.json it was taken of; after the story changes it is
// ignored rather than timing new steps by old ones.
test('actions are read only when they were measured of this steps.json', () => {
  const work = folder();
  assert.equal(readActions(work), undefined);

  fs.writeFileSync(path.join(work, 'steps.json'), 'v1');
  fs.writeFileSync(path.join(work, 'actions.json'), JSON.stringify({ story: fingerprint(work), steps: { 1: 250, 2: 400 } }));
  assert.deepEqual([...readActions(work)], [[1, 250], [2, 400]]);

  fs.writeFileSync(path.join(work, 'steps.json'), 'v2');
  assert.equal(readActions(work), undefined);
});

// Why: another worker holding the lock is waited for, not overwritten; once it lets go the story is added.
test('a story waits for the lock another worker holds', async () => {
  const out = folder();
  const lock = path.join(out, 'stories.json.lock');
  fs.writeFileSync(lock, '');
  setTimeout(() => fs.rmSync(lock), 100);

  await addStory(out, { slug: 'a' });

  assert.deepEqual(JSON.parse(fs.readFileSync(path.join(out, 'stories.json'), 'utf8')).stories, [{ slug: 'a' }]);
  assert.equal(fs.existsSync(lock), false);
});

// Why: a lock left by a run that was killed would hang every later run; after 30 seconds the run stops
// and says which file to delete. The clock is moved on rather than waited for.
test('a lock held for 30 seconds stops the run and names the file', async (t) => {
  const out = folder();
  const lock = path.join(out, 'stories.json.lock');
  fs.writeFileSync(lock, '');
  let now = 1_000_000;
  t.mock.method(Date, 'now', () => (now += 20_000));

  await assert.rejects(addStory(out, { slug: 'a' }), (error) =>
    error.message.includes(lock) && error.message.includes('held for 30 seconds'));
  assert.equal(fs.existsSync(lock), true);
  assert.equal(fs.existsSync(path.join(out, 'stories.json')), false);
});

// Why: only "the lock is taken" is worth waiting for; any other failure to take it (no rights, a full
// disk) is thrown at once rather than retried for half a minute.
test('a lock that cannot be made for another reason fails at once', async (t) => {
  const out = folder();
  t.mock.method(fs, 'openSync', () => {
    throw Object.assign(new Error('denied'), { code: 'EACCES' });
  });

  await assert.rejects(addStory(out, { slug: 'a' }), /denied/);
});

// Why: the drawing scripts are the .NET SDK's own, copied in at build time; a build that left one out
// would film without a cursor or covers.
test('every browser script is beside the package', () => {
  for (const name of ['cursor.js', 'look.js', 'slate.js', 'filming.js', 'redact.js']) assert.ok(browserScript(name).length > 0, name);
  assert.throws(() => browserScript('missing.js'), /ENOENT/);
});

// Why: a screenshot often arrives as a view into a larger buffer; its size is read from the view's own start.
test('a PNG inside a larger buffer says its own size', () => {
  const buffer = new Uint8Array(40);
  buffer.set([0, 0, 0x07, 0x80], 8 + 16);
  buffer.set([0, 0, 0x04, 0x38], 8 + 20);
  assert.deepEqual(pngSize(buffer.subarray(8)), { width: 1920, height: 1080 });
});
