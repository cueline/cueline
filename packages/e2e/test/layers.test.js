// Unit tests of the layers a story lays over cueline.json — its line, then its own settings — against
// the built package (npm run build first). The rules are the .NET SDK's ConfigLayers, rule for rule.
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');

const { Step, Story, stepsJson, storyEntry } = require('../dist/index.js');
const { merge, layer, parseConfig, parseSetting } = require('../dist/core/layers.js');
const { parseProject } = require('../dist/core/project.js');

const project = `{
  // A comment, as cueline.json allows.
  "url": "https://example.com",
  "capture": { "width": 1920, "height": 1080 },
  "look": { "highlight": "dim", "watermark": { "file": "logo.png", "opacity": 0.7 } },
  "lines": {
    "admin": {
      "url": "https://admin.example.com",
      "capture": { "width": 1600, "height": 900 },
      "look": { "highlight": "none", "scroll": "center" }
    }
  },
  "variants": { "short": { "look": { "watermark": { "opacity": 0.2 } } } },
}`;

// Why: the one rule every layer follows, as the .NET SDK's ConfigLayers.Merge — objects merged key by
// key all the way down, a list or a value replacing what was there, an explicit null switching a
// setting off, and a key merged into the one the file already had whatever its case.
// This test must not be changed without the owner's consent.
test('layers merge objects key by key and replace lists, values and nulls', () => {
  const target = parseConfig('{ "look": { "watermark": { "file": "logo.png", "opacity": 0.7 }, "outro": { "seconds": 3 } }, "encoding": { "formats": ["vertical", "square"], "crf": 18 } }');

  merge(target, parseConfig('{ "Look": { "Watermark": { "opacity": 0.4 }, "outro": null }, "encoding": { "formats": ["square"] } }'));

  assert.deepEqual(target, {
    look: { watermark: { file: 'logo.png', opacity: 0.4 }, outro: null },
    encoding: { formats: ['square'], crf: 18 },
  });
});

// Why: a setting is text, read the way its key is — the same table the .NET SDK reads it with — so
// "1280" is a number for capture.width and "outline" text for look.highlight; a key that is not a
// setting, or one the whole project shares, is refused with what was most likely meant.
// This test must not be changed without the owner's consent.
test('a setting is read the way its key is, and refused where a story may not set it', () => {
  assert.equal(parseSetting('capture.width', ' 1280 '), 1280);
  assert.equal(parseSetting('look.watermark.opacity', '0.4'), 0.4);
  assert.equal(parseSetting('wordTimings', 'TRUE'), true);
  assert.equal(parseSetting('look.highlight', 'outline'), 'outline');
  assert.deepEqual(parseSetting('languages', '["pl", "en"]'), ['pl', 'en']);
  assert.equal(parseSetting('voices.pl.voice', 'pl-PL-ZofiaNeural'), 'pl-PL-ZofiaNeural');
  assert.equal(parseSetting('look.outro', null), null);

  assert.throws(() => parseSetting('look.higlight', 'outline'), /Did you mean "look.highlight"/);
  assert.throws(() => parseSetting('paths.cache', 'elsewhere'), /whole project/);
  assert.throws(() => parseSetting('meta', '{}'), /same for every story of a line/);
  assert.throws(() => parseSetting('capture.width', 'wide'), /is a number/);
  assert.throws(() => parseSetting('wordTimings', 'yes'), /true or false/);
});

// Why: a story is recorded with cueline.json, then its line, then its own settings — the width from
// the story, the height, address and scroll from its line, the highlight from the story over its
// line's — and never with a variant, which is cut from a recording that already exists. The command
// line lays the same layers, so the film is cut at the size it was recorded at.
// This test must not be changed without the owner's consent.
test('a story is recorded with its line and its own settings laid over the file', () => {
  const settings = parseProject(project, { line: 'admin', settings: { 'capture.width': '1280', 'look.highlight': 'outline' } });

  assert.equal(settings.width, 1280);
  assert.equal(settings.height, 900);
  assert.equal(settings.url, 'https://admin.example.com');
  assert.equal(settings.highlight, 'outline');
  assert.equal(settings.scroll, 'center');

  const laid = layer(parseConfig(project), { line: 'admin' });
  assert.equal(laid.look.watermark.opacity, 0.7);
  assert.equal(laid.lines.admin.capture.width, 1600);
});

// Why: backward compatibility, and the default line. A story that says nothing, in a project without
// lines, reads the file as it stands; in a project with a line marked "default": true it is in that
// line; and a misspelt line, or a line changing a setting of the whole project, stops the story
// before anything is recorded.
// This test must not be changed without the owner's consent.
test('a story without a line gets the file, or the default line; a wrong line is refused', () => {
  const plain = '{ "capture": { "width": 1600, "height": 900, "zoom": 1.25 }, "look": { "highlight": "outline" } }';
  assert.deepEqual(parseProject(plain), parseProject(plain, {}));
  assert.equal(layer(parseConfig(plain), {}), undefined);
  assert.equal(parseProject(plain).width, 1280);

  const withDefault = '{ "capture": { "width": 1920 }, "lines": { "a": { "capture": { "width": 1280 } }, "b": { "default": true, "capture": { "width": 1600 } } } }';
  assert.equal(parseProject(withDefault).width, 1600);
  assert.equal(parseProject(withDefault, { line: 'a' }).width, 1280);

  assert.throws(() => parseProject(project, { line: 'admim' }), /No line is called "admim".*Did you mean "admin"/);
  assert.throws(
    () => parseProject('{ "lines": { "x": { "default": true }, "y": { "default": true } } }'),
    /"x" and "y" are all marked "default": true/,
  );
  assert.throws(() => parseProject('{ "lines": { "x": { "paths": { "cache": "c" } } } }', { line: 'x' }), /"paths.cache" in line "x".*whole project/);
});

// Why: the command line reads a TypeScript story's line and settings from steps.json and stories.json,
// exactly where the .NET SDK writes them — after "since", the settings as text sorted by key, a
// switched-off setting as null — and a story that says nothing writes neither.
// This test must not be changed without the owner's consent.
test('a story writes its line and settings into steps.json and stories.json', () => {
  const story = new Story(
    'In a line',
    { line: ' admin ', since: '2.0', settings: { 'look.outro': null, 'capture.width': 1280, 'look.highlight': 'outline' } },
    [Step.still().cue('en', 'Something.')],
  );

  assert.equal(story.line, 'admin');
  assert.deepEqual(Object.keys(story.settings), ['capture.width', 'look.highlight', 'look.outro']);
  assert.match(
    stepsJson(story),
    /"since": "2.0",\n  "line": "admin",\n  "settings": \{\n    "capture.width": "1280",\n    "look.highlight": "outline",\n    "look.outro": null\n  \}\n\}$/,
  );
  assert.deepEqual(storyEntry(story, 'en'), {
    slug: 'in-a-line',
    order: undefined,
    title: 'in-a-line',
    line: 'admin',
    settings: { 'capture.width': '1280', 'look.highlight': 'outline', 'look.outro': null },
  });

  const plain = stepsJson(new Story('Plain', {}, [Step.still().cue('en', 'Something.')]));
  assert.ok(!plain.includes('"line"') && !plain.includes('"settings"'));

  assert.throws(() => new Story('A', { settings: { 'look.higlight': 'outline' } }, []), /story 'a'.*Did you mean "look.highlight"/);
  assert.throws(() => new Story('A', { settings: { 'look.highlight': 'outline', 'Look.Highlight': 'dim' } }, []), /twice/);
});
