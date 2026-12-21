// Unit tests of the run's environment, JSONC reading and the contract files on disk, against the built
// package (npm run build first). Each says why it exists.
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');

const { isSet, readEnvironment, plays } = require('../dist/core/contract.js');
const { stripJsonc } = require('../dist/core/jsonc.js');
const { writeText, clear, fingerprint, addStory, pngSize } = require('../dist/node/files.js');

const made = [];

function folder() {
  const where = fs.mkdtempSync(path.join(os.tmpdir(), 'cueline-e2e-'));
  made.push(where);
  return where;
}

test.after(() => {
  for (const where of made) fs.rmSync(where, { recursive: true, force: true });
});

// Why: a flag set to "0", "false" or nothing must read as unset, as the .NET SDK reads it.
test('a flag is set by anything but empty, 0 or false', () => {
  for (const value of [undefined, '', ' ', '0', 'false', 'FALSE']) assert.equal(isSet(value), false, String(value));
  for (const value of ['1', 'true', 'yes']) assert.equal(isSet(value), true, value);
});

// Why: describing and measuring read the story's working folder; without CUELINE_WORK the run must say so.
test('describing and measuring need the working folder', () => {
  const env = values => readEnvironment(n => values[n]);
  assert.throws(() => env({ CUELINE_MEASURE: '1', CUELINE_OUT: '/o' }), /CUELINE_WORK/);
  assert.throws(() => env({ CUELINE_DESCRIBE: '1', CUELINE_OUT: '/o' }), /CUELINE_WORK/);
  assert.equal(env({ CUELINE_FRAMES: '1', CUELINE_OUT: '/o' }).kind, 'frames');
});

// Why: a value set to an empty string is not a value; a story named "" must not narrow the run to nothing.
test('an empty value is no value', () => {
  const environment = readEnvironment(n => ({ CUELINE_STORY: '', CUELINE_LANG: 'pl' })[n]);
  assert.equal(environment.story, undefined);
  assert.equal(environment.language, 'pl');
});

// Why: a listing or an unnamed run plays every story; a named run plays only that one.
test('a run plays the named story only, unless it lists them all', () => {
  assert.equal(plays({ kind: 'record', story: 'a' }, 'a'), true);
  assert.equal(plays({ kind: 'record', story: 'a' }, 'b'), false);
  assert.equal(plays({ kind: 'list', story: 'a' }, 'b'), true);
  assert.equal(plays({ kind: 'plain', story: undefined }, 'b'), true);
});

// Why: cueline.json is JSONC; comments and trailing commas go, and a string that looks like a comment stays.
test('comments and trailing commas are taken out, strings are left alone', () => {
  const text = `{
    // a line comment
    "url": "https://example.com/a//b", /* a block */
    "quote": "say \\"hi\\" // not a comment",
    "list": [1, 2,],
  }`;
  assert.deepEqual(JSON.parse(stripJsonc(text)), {
    url: 'https://example.com/a//b',
    quote: 'say "hi" // not a comment',
    list: [1, 2],
  });
});

// Why: an unclosed block comment ends the text instead of hanging the reader.
test('an unclosed block comment runs to the end', () => {
  assert.equal(stripJsonc('{"a": 1} /* never closed').trim(), '{"a": 1}');
});

// Why: every contract file is compared byte for byte with the .NET SDK's: UTF-8 without a mark, \n only.
test('contract files are written with \\n only, the folder made first', () => {
  const file = writeText(path.join(folder(), 'deep', 'er'), 'steps.json', '{\r\n  "a": "ż"\r\n}\r\n');
  const bytes = fs.readFileSync(file);
  assert.notEqual(bytes[0], 0xef);
  assert.equal(bytes.toString('utf8'), '{\n  "a": "ż"\n}\n');
});

// Why: clearing an earlier run removes only the files named, and a folder that is not there is fine.
test('clearing removes only the matching files', () => {
  const where = folder();
  for (const name of ['take-1.mkv', 'take-2.mkv', 'steps.json']) fs.writeFileSync(path.join(where, name), 'x');
  clear(where, /^take-.*\.mkv$/);
  assert.deepEqual(fs.readdirSync(where), ['steps.json']);
  clear(path.join(where, 'not-there'), /.*/);
});

// Why: measurements belong to one version of a story; the fingerprint is the SHA-256 of its steps.json, and empty before it.
test('the fingerprint is the hash of steps.json, empty without one', () => {
  const work = folder();
  assert.equal(fingerprint(work), '');
  fs.writeFileSync(path.join(work, 'steps.json'), 'abc');
  assert.equal(fingerprint(work), 'ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad');
});

// Why: several workers list at once; each story appears once, and listing it again replaces it.
test('stories.json holds each story once, however many workers list', async () => {
  const out = folder();
  await Promise.all(['a', 'b', 'c', 'a'].map(slug => addStory(out, { slug, name: slug })));
  await addStory(out, { slug: 'b', name: 'B again' });
  const stories = JSON.parse(fs.readFileSync(path.join(out, 'stories.json'), 'utf8')).stories;
  assert.deepEqual(stories.map(s => s.slug).sort(), ['a', 'b', 'c']);
  assert.equal(stories.find(s => s.slug === 'b').name, 'B again');
  assert.equal(fs.existsSync(path.join(out, 'stories.json.lock')), false);
});

// Why: an inset's size is read from the PNG itself; width and height are big-endian at fixed places.
test('a PNG says its own size', () => {
  const png = new Uint8Array(24);
  png.set([0x89, 0x50, 0x4e, 0x47], 0);
  png.set([0, 0, 2, 0x80], 16);
  png.set([0, 0, 1, 0xe0], 20);
  assert.deepEqual(pngSize(png), { width: 640, height: 480 });
});
