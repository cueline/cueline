// Unit tests of covering data — Redaction, Step.redact and look.redact — against the built package
// (npm run build first). The rules are the .NET SDK's Redaction and RedactLook, rule for rule; the
// covering itself is the .NET package's own redact.js, run in the page.
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');

const { Step, Story, stepsJson, Redaction, REDACT_PRESETS } = require('../dist/index.js');
const { redactionsJson } = require('../dist/core/timeline.js');
const { parseProject } = require('../dist/core/project.js');
const { redactExpression } = require('../dist/core/redaction.js');
const { frameWarnings } = require('../dist/playwright/redactor.js');

// Why: a story names what to cover in four ways, and a mistake in any of them is refused when the
// story is read, not halfway through a recording where the page would quietly cover nothing.
test('a redaction is a selector, a pattern, a rectangle or an element, and an empty one is refused', () => {
  assert.equal(Redaction.selector(' [data-secret] ').value, '[data-secret]');
  assert.equal(Redaction.text('email').kind, 'text');
  assert.deepEqual(Redaction.rectangle(10, 20, 300, 40).area, { x: 10, y: 20, width: 300, height: 40 });

  let asked = 0;
  const element = Redaction.element(() => asked++);
  assert.equal(element.kind, 'element');
  assert.equal(asked, 0, 'the function is never called while the story is read');

  assert.throws(() => Redaction.selector(' '), /needs a selector/);
  assert.throws(() => Redaction.text(''), /needs a pattern/);
  assert.throws(() => Redaction.text('(unclosed'), /Redaction\.text: "\(unclosed" is neither a preset \(email, token, iban, card\) nor a regular expression/);
  assert.throws(() => Redaction.rectangle(0, 0, 0, 10), RangeError);
  assert.throws(() => Redaction.rectangle(0, 0, 1.5, 10), RangeError);
  assert.throws(() => Redaction.element('#email'), TypeError);
});

// Why: the presets are the .NET SDK's, character for character, so a film from TypeScript covers what
// one from .NET does; a name that is no preset is the pattern itself.
test('a preset becomes its expression and covers what it is named for', () => {
  assert.deepEqual(Object.keys(REDACT_PRESETS), ['email', 'token', 'iban', 'card']);
  assert.equal(redactExpression(' email '), REDACT_PRESETS.email);
  assert.equal(redactExpression('[0-9]{4}'), '[0-9]{4}');

  const finds = (preset, text) => new RegExp(REDACT_PRESETS[preset]).test(text);
  assert.ok(finds('email', 'write to tom@example.com today'));
  assert.ok(finds('token', 'eyJhbGciOi.eyJzdWIiOi.c2lnbmF0dXJl'));
  assert.ok(finds('iban', 'PL61 1090 1014 0000 0712 1981 2874'));
  assert.ok(finds('card', '4111 1111 1111 1111'));
  assert.ok(!finds('email', 'no address here'));
});

// Why: .redact takes a function (an element) or a Redaction, keeps them in order, and an off-camera
// part that covers something covers it off camera too — its data stays on screen after the cut.
test('a step collects its redactions, and off-camera work collects those of its parts', () => {
  const find = () => 'locator';
  const step = Step.do(() => undefined).redact(find).redact(Redaction.text('email'));

  assert.deepEqual(step.redactions.map(r => r.kind), ['element', 'text']);
  assert.equal(step.redactions[0].find, find);
  assert.throws(() => Step.do(() => undefined).redact('#email'), /redact takes a function/);

  const signIn = [Step.do(() => undefined).redact(Redaction.selector('.account')), Step.do(() => undefined)];
  const offCamera = Step.offCamera(signIn, [Step.do(() => undefined).redact(Redaction.rectangle(0, 0, 10, 10))]);
  assert.deepEqual(offCamera.redactions.map(r => r.kind), ['selector', 'area']);
  assert.deepEqual(Step.offCamera(() => undefined).redact(Redaction.selector('.x')).redactions.length, 1);
});

// Why: covering changes what the film shows, never the story: steps.json stays the same file, byte for
// byte, with or without it, as the .NET SDK writes it.
test('steps.json is the same with or without covering', () => {
  const build = covered => [
    Step.do(() => undefined).cue('en', 'Your profile shows the address we write to.'),
    covered
      ? Step.do(() => undefined).cue('en', 'And the token.').redact(() => 'locator').redact(Redaction.text('token'))
      : Step.do(() => undefined).cue('en', 'And the token.'),
  ];

  assert.equal(stepsJson(new Story('Profile', {}, build(true))), stepsJson(new Story('Profile', {}, build(false))));
});

// Why: look.redact is read as the .NET SDK's RedactLook.From reads it: off unless asked for, the colour
// from the brand when the project does not say, and a bad style, colour or pattern stops the run.
test('look.redact is read as the .NET SDK reads it', () => {
  assert.equal(parseProject('{}').redact, undefined);

  assert.deepEqual(
    parseProject('{ "look": { "Redact": { "patterns": ["email", " email "], "selectors": ["[data-secret]", " ", "[data-secret]"], "style": "BLUR", "color": "#abc" } } }').redact,
    { style: 'blur', color: '#aabbcc', selectors: ['[data-secret]'], patterns: ['email'] },
  );

  // The darker of the brand's background and text; a colour written in look.redact wins over it.
  const brand = '"brand": { "colors": { "background": "#FFFFFF", "text": "#202040" } }';
  assert.deepEqual(parseProject(`{ ${brand} }`).redact, { style: 'box', color: '#202040', selectors: [], patterns: [] });
  assert.equal(parseProject(`{ ${brand}, "look": { "redact": { "selectors": [".a"] } } }`).redact.color, '#202040');
  assert.equal(parseProject(`{ ${brand}, "look": { "redact": { "color": "#00ff00" } } }`).redact.color, '#00ff00');
  assert.equal(parseProject('{ "look": { "redact": {} } }').redact.color, '#111111');

  assert.throws(() => parseProject('{ "look": { "redact": { "style": "pixelate" } } }'), /"look\.redact\.style" is "pixelate"; it can be "box" or "blur"/);
  assert.throws(() => parseProject('{ "look": { "redact": { "color": "black" } } }'), /"look\.redact\.color" is "black"; write it as #rrggbb or #rgb/);
  assert.throws(() => parseProject('{ "look": { "redact": { "patterns": ["(["] } } }'), /"look\.redact\.patterns" in cueline\.json: "\(\[" is neither a preset/);
  assert.throws(() => parseProject('{ "look": { "redact": { "patterns": [" "] } } }'), /a pattern is empty/);
});

// Why: redactions.json is a contract file (docs/contract/redactions.schema.json): the render report
// reads it, and warns when something was asked to be covered and nothing was.
test('redactions.json is written as the contract says', () => {
  assert.equal(redactionsJson(3), '{\n  "cueline": "0.1",\n  "places": 3\n}');
  assert.equal(redactionsJson(0), '{\n  "cueline": "0.1",\n  "places": 0\n}');
  assert.deepEqual(JSON.parse(redactionsJson(1, [], ['covered whole'])).warnings, ['covered whole']);
});

// Why: a frame covered whole hides what the story may have meant to show; the render has to say so, in the
// same words as the .NET SDK.
// This test must not be changed without the owner's consent.
test('every frame covered whole is warned about, and nothing else', () => {
  const warnings = frameWarnings(['s:/:p', 'frame:iframe#ad on /', 'f:/:input']);

  assert.deepEqual(warnings, [
    'the frame iframe#ad on / is sandboxed without "allow-scripts", so nothing inside it could be covered: it was covered whole. Check the film before publishing it.',
  ]);
});
