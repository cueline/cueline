// Unit tests of the story model and the contract files, against the built package (npm run build first).
// Each says why it exists; the conformance cases themselves are checked by scripts/conformance.js
// through a real test runner.
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');

const { Step, Story, stepsJson, toJson, slugFrom, readEnvironment, InsetSource } = require('../dist/index.js');
const { timelineJson, actionsJson, controlCrop } = require('../dist/core/timeline.js');
const { parseProject, narrationFrom, actionsFrom } = require('../dist/core/project.js');

// Why: steps.json is compared byte for byte with the .NET SDK's, which escapes exactly where
// System.Text.Json's relaxed encoder does. These are the characters that encoder was seen to escape
// and to leave alone (probed on .NET 10).
test('strings are escaped where .NET escapes them, and nowhere else', () => {
  const cases = [
    ['\u0001\b\f\n\r\t\u001f', '"\\u0001\\b\\f\\n\\r\\t\\u001F"'],
    ['"\\/', '"\\"\\\\/"'],
    ["<>&'+`", "\"<>&'+`\""],
    ['\u007f\u0080\u0085 ', '"\\u007F\\u0080\\u0085\\u00A0"'],
    ['­ÿął؀​€�', '"­ÿął؀​€�"'],
    ['  　﻿﷐͸', '"\\u2028\\u2029\\u3000\\uE000\\uFEFF\\uFDD0\\u0378"'],
    ['\u{1F600}', '"\\uD83D\\uDE00"'],
    ['Kraków, łódź', '"Kraków, łódź"'],
  ];
  for (const [text, json] of cases) assert.equal(toJson(text), json);
});

// Why: clipSeconds and inset sizes are doubles, and .NET writes them in its own shortest form.
test('numbers are written in .NET round-trip form', () => {
  assert.equal(toJson([4, 0.32, 1e-5, 1.5e21, 0.1 + 0.2, 123456789012.5, 1e-7, 100, 0.0001, 1e15, 1e16, 1e17]),
    '[\n  4,\n  0.32,\n  1E-05,\n  1.5E+21,\n  0.30000000000000004,\n  123456789012.5,\n  1E-07,\n  100,\n  0.0001,\n  1000000000000000,\n  10000000000000000,\n  1E+17\n]');
  assert.equal(toJson({}), '{}');
  assert.equal(toJson([]), '[]');
  assert.equal(toJson({ a: undefined, b: 1 }), '{\n  "b": 1\n}');
});

// Why: a story with no slug of its own publishes as its name, by the .NET SDK's rule for class names.
test('a story name becomes the slug the .NET SDK would make', () => {
  assert.equal(slugFrom('LookingUpADestination'), 'looking-up-a-destination');
  assert.equal(slugFrom('HTMLExportTest'), 'html-export');
  assert.equal(slugFrom('Step2Story'), 'step-2');
  assert.equal(slugFrom('Looking up a destination'), 'looking-up-a-destination');
  assert.equal(slugFrom('Add_Customer'), 'add_-customer');
});

// Why: off-camera work made of parts of other stories may itself contain off-camera parts; the .NET
// SDK plays every one of them, and a part switched off by its condition is skipped.
test('off-camera parts play every part that runs, nested ones included', async () => {
  const played = [];
  const inner = Step.offCamera([Step.do(() => played.push('inner')), Step.do(() => played.push('off')).when(() => false)]);
  const outer = Step.offCamera([Step.do(() => played.push('first'))], [inner]);

  await outer.action();

  assert.deepEqual(played, ['first', 'inner']);
  assert.equal(outer.offCameraParts.length, 2);
});

// Why: numbering comes from positions, off-camera work takes none, languages keep first-seen order,
// and the title is the first chapter — the rules every frozen case depends on.
test('a story numbers its steps and collects its languages', () => {
  const story = new Story('A', { order: 2, meta: { z: '1', a: '2' } }, [
    Step.offCamera(() => undefined),
    Step.still().cue('pl', 'Raz').chapter('en', 'One'),
    Step.do(() => undefined).cue('en', 'Two', 'Three').hold(1500).closeUp(),
    Step.clip('intro.html', 4).cue('en', 'Clip'),
  ]);

  assert.deepEqual(story.steps.map(s => s.n), [undefined, 1, 2, 3]);
  assert.deepEqual(story.languages, ['pl', 'en']);
  assert.equal(story.titleFor('en'), 'One');
  assert.equal(story.titleFor('pl'), 'a');

  const json = stepsJson(story);
  assert.match(json, /"meta": \{\n    "a": "2",\n    "z": "1"\n  \}/);
  assert.match(json, /"closeUp": true,\n      "holdMs": 1500/);
  assert.match(json, /"clip": "intro.html",\n      "clipSeconds": 4/);
  assert.ok(!json.includes('null'));
  assert.ok(!json.endsWith('\n'));
});

// Why: a title the story declares names the whole film, so it wins over the opening chapter on the
// card, in describe and in the index — as in the .NET SDK — and a story without chapters still has a
// title in every language it speaks.
// This test must not be changed without the owner's consent.
test('a declared title wins over the first chapter', () => {
  const chaptered = new Story('A', { title: 'Jak dodać klienta' }, [
    Step.still().chapter('pl', 'Przejście do listy klientów').cue('pl', 'Raz'),
  ]);
  const plain = new Story('B', { title: 'Jak dodać klienta' }, [Step.still().cue('pl', 'Raz').cue('en', 'One')]);

  assert.equal(chaptered.titleFor('pl'), 'Jak dodać klienta');
  assert.deepEqual(JSON.parse(stepsJson(plain)).titles, { pl: 'Jak dodać klienta', en: 'Jak dodać klienta' });
});

// Why: the same mistakes the .NET SDK refuses are refused here, with no browser involved.
test('a story refuses what the .NET SDK refuses', () => {
  assert.throws(() => Step.offCamera(() => undefined).cue('en', 'x'), /off-camera step cannot be narrated/);
  assert.throws(() => Step.still().cue('en', '  '), /cannot be empty/);
  assert.throws(() => Step.still().chapter('en', 'a').chapter('EN', 'b'), /already opens a chapter/);
  assert.throws(() => Step.still().inset('a.png').inset('b.png'), /already shows an inset/);
  assert.throws(() => Step.still().inset('a.png', { size: 0.95 }), /between 0.05 and 0.9/);
  assert.throws(() => new Story('A', { skipUntilStep: 2 }, [Step.still()]), /only has 1/);
  assert.throws(() => new Story('A', {}, [Step.agenda(), Step.still().cue('en', 'x')]), /no chapter follows it/);
  assert.throws(() => new Story('A', {}, [Step.still().anchor('x'), Step.still().anchor('x')]), /both anchored/);
  // A marked word (.At() in .NET) is refused until the TypeScript runners can act on it.
  assert.throws(() => new Story('A', {}, [Step.still().cue('en', 'Press [[at:save|Save]].')]), /not in the TypeScript package yet/);
  assert.equal(InsetSource.file('loop.GIF').kind, 'video');
  assert.equal(InsetSource.file('board.png').kind, 'image');
});

// Why: exactly one kind of run is set at a time; a flag is set when it is anything but empty, 0 or false.
test('the environment says what kind of run this is', () => {
  const env = values => readEnvironment(n => values[n]);
  assert.equal(env({}).kind, 'plain');
  assert.equal(env({ CUELINE_RECORD: 'false', CUELINE_OUT: '/o' }).kind, 'plain');
  assert.equal(env({ CUELINE_DESCRIBE: '1', CUELINE_WORK: '/w', CUELINE_OUT: '/w' }).kind, 'describe');
  assert.throws(() => env({ CUELINE_RECORD: '1', CUELINE_MEASURE: '1', CUELINE_OUT: '/o' }), /exactly one kind/);
  assert.throws(() => env({ CUELINE_RECORD: '1' }), /CUELINE_OUT/);
});

// Why: timeline.json is rebased onto each take's own clock, and a cut is split between takes, as the
// .NET writer does; the renderer cuts the film from exactly these numbers.
test('the timeline is written take by take', () => {
  const steps = [
    { n: 1, startMs: 100, actionEndMs: 150, endMs: 200, marks: [{ x: 1.4, y: 2, w: 3, h: 4 }] },
    { n: 2, startMs: 1100, actionEndMs: 1150, endMs: 1200, marks: [] },
  ];
  const json = JSON.parse(timelineJson(steps, [{ fromMs: 900, toMs: 1050 }], [
    { n: 0, video: 'a.webm', startedAtMs: 0, closedAtMs: 1000, slateEndedAtMs: 50 },
    { n: 1, video: 'b.webm', startedAtMs: 1000, closedAtMs: 2000, slateEndedAtMs: 1040 },
  ]));
  assert.deepEqual(json.takes[0].cuts, [{ fromMs: 900, toMs: 1000 }]);
  assert.deepEqual(json.takes[1].cuts, [{ fromMs: 0, toMs: 50 }]);
  assert.equal(json.takes[1].steps[0].startMs, 100);
  assert.equal(json.takes[1].slateEndedAtMs, 40);
  assert.deepEqual(json.takes[0].steps[0].marks, [{ x: 1, y: 2, w: 3, h: 4 }]);
  assert.equal(json.takes[1].steps[0].marks, undefined);

  assert.equal(JSON.parse(actionsJson(steps, 'f')).steps['2'], 50);
});

// Why: the picture of a control is cut from the screen with room round it, and never when it would be
// nearly the whole screen — the same crop as the .NET SDK's, so the guide looks the same.
test('the control crop matches the .NET rule', () => {
  assert.deepEqual(controlCrop([{ x: 100, y: 100, w: 40, h: 20 }], 1280, 720), { x: 76, y: 76, w: 88, h: 68 });
  assert.equal(controlCrop([{ x: 0, y: 0, w: 1200, h: 700 }], 1280, 720), undefined);
  assert.equal(controlCrop([], 1280, 720), undefined);
});

// Why: the size of the picture, the narration and the measurements come from files cueline leaves; a
// comment in cueline.json, or a measurement of another story, must not break or mislead a run.
test('cueline.json, voice.json and actions.json are read as cueline writes them', () => {
  const settings = parseProject('{ // c\n "languages": ["EN", "pl"], "capture": { "width": 1920, "height": 1080, "zoom": 1.5 },\n "look": { "highlight": "outline" }, /* x */ "url": "http://a//b", }');
  assert.deepEqual(settings.languages, ['en', 'pl']);
  assert.equal(settings.width, 1280);
  assert.equal(settings.height, 720);
  assert.equal(settings.highlight, 'outline');
  assert.equal(settings.url, 'http://a//b');

  const voice = '{"languages":{"pl":{"voice":"v","steps":[{"n":1,"ms":900,"clips":[]}]}},"longestPerStep":{"1":1200}}';
  assert.equal(narrationFrom(voice, 'pl').get(1), 900);
  assert.equal(narrationFrom(voice, undefined).get(1), 1200);
  assert.equal(actionsFrom('{"story":"abc","steps":{"1":40}}', 'abc').get(1), 40);
  assert.equal(actionsFrom('{"story":"abc","steps":{"1":40}}', 'other'), undefined);
});

// Why: look.outline is read by the TypeScript runtime itself, so it has to give look.js the same frame
// the .NET SDK does: today's frame when the project says nothing, the project's values when it does,
// the brand's accent when only a brand is declared, and a clear error naming the key on a bad value.
test('look.outline is read over the defaults, as the .NET SDK reads it', () => {
  assert.deepEqual(parseProject('{}').outline, { color: '#ff3b30', widthPx: 3, holdMs: 1100, fadeMs: 380 });
  assert.deepEqual(
    parseProject('{ "look": { "highlight": "outline", "outline": { "color": "#0A0", "holdMs": 2000 } } }').outline,
    { color: '#00aa00', widthPx: 3, holdMs: 2000, fadeMs: 380 },
  );
  assert.equal(parseProject('{ "brand": { "colors": { "accent": "#123456" } } }').outline.color, '#123456');
  assert.throws(() => parseProject('{ "look": { "outline": { "color": "red" } } }'), /look\.outline\.color/);
  assert.throws(() => parseProject('{ "look": { "outline": { "fadeMs": -1 } } }'), /look\.outline\.fadeMs/);
});

// Why: look.timing is read as the .NET SDK reads it, and a name it does not know stops the run
// rather than timing a whole film in a way nobody chose.
test('look.timing reads by name and refuses what it does not know', () => {
  const { timingFrom, settingsFrom } = require('../dist/core/project.js');
  assert.equal(timingFrom(undefined), 'auto');
  assert.equal(timingFrom('Show-First'), 'show-first');
  assert.equal(timingFrom('act-last'), 'act-last');
  assert.equal(settingsFrom({ look: { timing: 'show-first' } }).timing, 'show-first');
  assert.throws(() => timingFrom('late'), /look\.timing/);
});

// Why: a step owes its sentence the time the action does not fill, and nothing before a render has
// measured both or when it is fleeting; actFirst() and actLast() override look.timing for one step.
test('a step owes its narrator the sentence less the action', () => {
  const { owedToTheNarrator } = require('../dist/core/step.js');
  const said = new Map([[1, 900]]);
  const took = new Map([[1, 200]]);
  assert.equal(owedToTheNarrator(Step.do(async () => {}), 1, said, took), 700);
  assert.equal(owedToTheNarrator(Step.do(async () => {}), 1, said, undefined), 0);
  assert.equal(owedToTheNarrator(Step.do(async () => {}).fleeting(), 1, said, took), 0);
  assert.equal(Step.do(async () => {}).actFirst().timing, 'show-first');
  assert.equal(Step.do(async () => {}).actLast().timing, 'act-last');
  assert.equal(Step.do(async () => {}).timing, undefined);
});

// Why: one rule for a language code on both sides: any spelling becomes the form the .NET SDK writes,
// so a story in TypeScript and one in .NET name the same film; what is not a language is refused.
test('a language code in any spelling becomes its canonical form', () => {
  const { canonicalLanguage } = require('../dist/core/language.js');
  const cases = [
    ['en', 'en'], ['EN', 'en'], ['pt_br', 'pt-BR'], ['PT-BR', 'pt-BR'], ['zh_hant_tw', 'zh-Hant-TW'],
    ['es-419', 'es-419'], ['sl-ROZAJ', 'sl-rozaj'], ['en-US-x-TWAIN', 'en-US-x-twain'],
  ];
  for (const [code, canonical] of cases) assert.equal(canonicalLanguage(code), canonical);
  for (const code of ['', 'e', 'engl', 'en-', 'en--GB', 'en GB', ' en', 'en-abcdefghi', 'pl-ł', undefined, 7])
    assert.equal(canonicalLanguage(code), undefined);
});

// Why: a cue, a chapter and cueline.json name one language however each is spelt, as in .NET.
test('a story and cueline.json keep languages in canonical form', () => {
  const step = Step.still().cue('pt_br', 'Olá.').chapter('PT-BR', 'Início');
  assert.deepEqual(step.languages, ['pt-BR']);
  assert.deepEqual(step.cuesFor('pt-br'), ['Olá.']);
  assert.deepEqual(parseProject('{ "languages": ["pt_br", "PT-BR", "en"] }').languages, ['pt-BR', 'en']);
  assert.throws(() => parseProject('{ "languages": ["en GB"] }'), /not a language code/);
});

// Why: a voice.json left by a run before languages were canonical names `en-gb`; the film of `en-GB`
// still finds its narration there, so the picture waits for the voice as before.
test('voice.json is read whatever case it names a language in', () => {
  const voice = '{"languages":{"en-gb":{"voice":"v","steps":[{"n":1,"ms":900,"clips":[]}]}},"longestPerStep":{"1":1200}}';
  assert.equal(narrationFrom(voice, 'en-GB').get(1), 900);
});

// Why: a language that is not a language code stops the story as it is read, with its step, as in .NET.
test('a story with a wrong language stops as it is read', () => {
  assert.throws(
    () => new Story('Says Klingon', {}, [Step.still().cue('en', 'One.'), Step.still().chapter('Klingon', 'Two')]),
    /step 2 of 'says-klingon' speaks in 'klingon', which is not a language code/,
  );
});
