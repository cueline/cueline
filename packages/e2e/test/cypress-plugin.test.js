// Unit tests of the Node half of Cueline for Cypress (cypress/plugin), against the built package (npm run
// build first). Cypress is not started: the plugin is handed a fake `on` that keeps its handlers and a
// fake config, and the handlers are called as Cypress would call them.
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');

const { cueline } = require('../dist/cypress/plugin.js');
const { VARIABLES } = require('../dist/core/contract.js');

const made = [];

function folder() {
  const where = fs.mkdtempSync(path.join(os.tmpdir(), 'cueline-cypress-'));
  made.push(where);
  return where;
}

test.after(() => {
  for (const where of made) fs.rmSync(where, { recursive: true, force: true });
});

/**
 * Runs the plugin with exactly these CUELINE_* variables (the rest unset, as before afterwards) and
 * returns what it registered and the config it handed back.
 */
function plugin(variables, { config = { env: {}, expose: {} }, options } = {}) {
  const saved = {};
  for (const name of VARIABLES) {
    saved[name] = process.env[name];
    delete process.env[name];
  }
  for (const [name, value] of Object.entries(variables)) process.env[name] = value;

  const handlers = { task: {} };
  const on = (event, handler) => {
    if (event === 'task') Object.assign(handlers.task, handler);
    else handlers[event] = handler;
  };

  try {
    const returned = cueline(on, config, options);
    return { returned, config, handlers };
  } finally {
    for (const name of VARIABLES) {
      if (saved[name] === undefined) delete process.env[name];
      else process.env[name] = saved[name];
    }
  }
}

/** A project folder with this cueline.json. */
function project(json) {
  const root = folder();
  fs.writeFileSync(path.join(root, 'cueline.json'), json);
  return root;
}

const launch = () => ({ args: [], preferences: {} });
const electron = { name: 'electron', family: 'chromium' };
const chrome = { name: 'chrome', family: 'chromium' };
const firefox = { name: 'firefox', family: 'firefox' };

// Why: the specs read the run from Cypress.expose on Cypress 16 and from Cypress.env before it; only the
// variables cueline render set reach them, and a plain run leaves the browser and video alone.
test('a plain run hands the set variables to the specs and changes nothing else', () => {
  const { returned, config, handlers } = plugin({ CUELINE_STORY: 'publish', CUELINE_LANG: 'pl' });

  assert.equal(returned, config);
  assert.deepEqual(config.env, { CUELINE_STORY: 'publish', CUELINE_LANG: 'pl' });
  assert.deepEqual(config.expose, { CUELINE_STORY: 'publish', CUELINE_LANG: 'pl' });
  assert.equal(config.viewportWidth, undefined);
  assert.equal(config.video, undefined);

  const given = launch();
  assert.equal(handlers['before:browser:launch'](firefox, given), given);
  assert.deepEqual(given, launch());
  assert.deepEqual(Object.keys(handlers.task).sort(), [
    'cueline:measured', 'cueline:prepare', 'cueline:recorded', 'cueline:still', 'cueline:stills', 'cueline:story', 'cueline:write',
  ]);
});

// Why: Cypress before 16 has no `expose`; the plugin must not make one up or fail on its absence.
test('an older Cypress without expose gets the variables in env only', () => {
  const { config } = plugin({ CUELINE_STORY: 'publish' }, { config: { env: {} } });

  assert.deepEqual(config.env, { CUELINE_STORY: 'publish' });
  assert.equal('expose' in config, false);
});

// Why: a film is the page at the project's size, and Cypress's video of it must keep every frame of the
// clapperboard, so compression is off.
test('a filmed run sizes the viewport to the project and turns Cypress\'s video on, uncompressed', () => {
  const out = folder();
  const { config } = plugin({
    CUELINE_RECORD: '1',
    CUELINE_OUT: out,
    CUELINE_PROJECT: project('{ "capture": { "width": 1280, "height": 720 } }'),
  });

  assert.equal(config.viewportWidth, 1280);
  assert.equal(config.viewportHeight, 720);
  assert.equal(config.video, true);
  assert.equal(config.videoCompression, false);
});

// Why: only Electron's video is the application at its own size; another browser on a filmed run would
// give a scaled picture, so it is refused with the fix.
test('a filmed run is refused in any browser but Electron, which is sized to the project', () => {
  const { handlers } = plugin({
    CUELINE_RECORD: '1',
    CUELINE_OUT: folder(),
    CUELINE_PROJECT: project('{ "capture": { "width": 1280, "height": 720 } }'),
  });

  assert.throws(() => handlers['before:browser:launch'](chrome, launch()), /chrome records a scaled picture.*Leave --browser out/);

  const given = handlers['before:browser:launch'](electron, launch());
  assert.deepEqual(given.preferences, { width: 1280, height: 720 });
  assert.deepEqual(given.args, []);
});

// Why: off camera (measuring, frames) any browser may run, but a Chromium one has to open its window at
// the project's size and at scale 1, or the stills and measurements are of another picture.
test('an unfilmed run opens Chromium at the project\'s size and leaves other browsers as they are', () => {
  const { config, handlers } = plugin({ CUELINE_FRAMES: '1', CUELINE_OUT: folder() });

  assert.equal(config.viewportWidth, 1920);
  assert.equal(config.viewportHeight, 1080);
  assert.equal(config.video, undefined);

  assert.deepEqual(handlers['before:browser:launch'](chrome, launch()).args, ['--window-size=1920,1080', '--force-device-scale-factor=1']);
  assert.deepEqual(handlers['before:browser:launch'](firefox, launch()), launch());
});

// Why: the specs cannot touch the disk; every contract file they make is written by these tasks, as
// cueline render expects it (\n only, the folder made first).
test('the write, story, stills and still tasks put the files where the run expects them', async () => {
  const out = folder();
  const { handlers } = plugin({ CUELINE_FRAMES: '1', CUELINE_OUT: out });
  const task = handlers.task;

  assert.equal(task['cueline:write']({ folder: path.join(out, 'deep'), name: 'steps.json', text: 'a\r\nb' }), null);
  assert.equal(fs.readFileSync(path.join(out, 'deep', 'steps.json'), 'utf8'), 'a\nb');

  assert.equal(await task['cueline:story']({ out, entry: { slug: 'one' } }), null);
  assert.deepEqual(JSON.parse(fs.readFileSync(path.join(out, 'stories.json'), 'utf8')).stories, [{ slug: 'one' }]);

  assert.equal(task['cueline:stills']({ text: '{}\r\n' }), null);
  assert.equal(fs.readFileSync(path.join(out, 'stills.json'), 'utf8'), '{}\n');

  const shot = path.join(folder(), 'shot.png');
  fs.writeFileSync(shot, 'png');
  assert.equal(task['cueline:still']({ from: shot, to: 'stills/step-01.png' }), null);
  assert.equal(fs.readFileSync(path.join(out, 'stills', 'step-01.png'), 'utf8'), 'png');
  assert.equal(fs.existsSync(shot), false);
});

// Why: a measurement counts only for the story it was taken of, so actions.json carries the fingerprint
// of steps.json as it stood when measured.
test('the measured task writes actions.json with the fingerprint of steps.json', () => {
  const work = folder();
  fs.writeFileSync(path.join(work, 'steps.json'), 'steps');
  const { handlers } = plugin({ CUELINE_MEASURE: '1', CUELINE_OUT: folder(), CUELINE_WORK: work });

  handlers.task['cueline:measured']({ steps: [{ n: 1, startMs: 100, actionEndMs: 350, endMs: 400, marks: [] }] });

  const actions = JSON.parse(fs.readFileSync(path.join(work, 'actions.json'), 'utf8'));
  assert.deepEqual(actions.steps, { 1: 250 });
  assert.match(actions.story, /^[0-9a-f]{64}$/);
});

// Why: Cypress opens its browser once per run; a story of another size would be scaled into the wrong
// picture, so it is stopped with the way out. A plain run draws nothing, so the size does not matter there.
test('preparing a story of another size than the run is refused, except on a plain run', () => {
  const root = project('{ "capture": { "width": 1280, "height": 720 } }');
  const wider = { settings: { 'capture.width': '1600' } };

  const filmed = plugin({ CUELINE_RECORD: '1', CUELINE_OUT: folder(), CUELINE_PROJECT: root });
  assert.throws(() => filmed.handlers.task['cueline:prepare'](wider), /1600×720.*once for the whole run, at 1280×720/);

  const plain = plugin({ CUELINE_PROJECT: root });
  const prepared = plain.handlers.task['cueline:prepare'](wider);
  assert.equal(prepared.settings.width, 1600);
  assert.equal(prepared.narration, undefined);
  assert.equal(prepared.actions, undefined);
});

// Why: a filmed run starts from an empty record/ (an old take would be taken for this one), times each
// step to its narration and its measured action, and hands the browser the .NET SDK's drawing scripts.
test('preparing a filmed run clears old takes and hands over narration, actions and scripts', () => {
  const out = folder();
  const work = folder();
  fs.mkdirSync(path.join(out, 'record'));
  fs.writeFileSync(path.join(out, 'record', 'old.webm'), 'x');
  fs.writeFileSync(path.join(out, 'record', 'keep.txt'), 'x');
  fs.writeFileSync(path.join(work, 'steps.json'), 'steps');
  fs.writeFileSync(path.join(work, 'voice.json'), JSON.stringify({ languages: { pl: { steps: [{ n: 1, ms: 1200 }] } } }));

  const { handlers } = plugin({ CUELINE_RECORD: '1', CUELINE_OUT: out, CUELINE_WORK: work, CUELINE_LANG: 'pl' });
  handlers.task['cueline:measured']({ steps: [{ n: 1, startMs: 0, actionEndMs: 300, endMs: 400, marks: [] }] });

  const prepared = handlers.task['cueline:prepare'](null);

  assert.deepEqual(fs.readdirSync(path.join(out, 'record')), ['keep.txt']);
  assert.deepEqual(prepared.narration, [[1, 1200]]);
  assert.deepEqual(prepared.actions, [[1, 300]]);
  assert.equal(prepared.settings.width, 1920);
  assert.deepEqual(Object.keys(prepared.scripts), ['cursor.js', 'look.js', 'slate.js', 'filming.js']);
  for (const text of Object.values(prepared.scripts)) assert.ok(text.length > 0);
});

// Why: a frames-only run replaces the stills of the last one but nothing else in stills/, and a measuring
// run must not be timed by an earlier measurement of itself.
test('preparing frames clears old stills; preparing a measurement reads no actions', () => {
  const out = folder();
  const work = folder();
  fs.mkdirSync(path.join(out, 'stills'));
  for (const name of ['step-01.png', 'step-01-control.png', 'cover.png']) fs.writeFileSync(path.join(out, 'stills', name), 'x');
  fs.writeFileSync(path.join(work, 'actions.json'), JSON.stringify({ story: '', steps: { 1: 300 } }));
  fs.writeFileSync(path.join(work, 'voice.json'), JSON.stringify({ longestPerStep: { 1: 900 } }));

  const frames = plugin({ CUELINE_FRAMES: '1', CUELINE_OUT: out, CUELINE_WORK: work });
  const prepared = frames.handlers.task['cueline:prepare'](null);
  assert.deepEqual(fs.readdirSync(path.join(out, 'stills')), ['cover.png']);
  assert.deepEqual(prepared.actions, [[1, 300]]);
  assert.equal(prepared.narration, undefined);

  const measure = plugin({ CUELINE_MEASURE: '1', CUELINE_OUT: folder(), CUELINE_WORK: work });
  assert.equal(measure.handlers.task['cueline:prepare'](null).actions, undefined);
});

// Why: the timeline waits for its video, which Cypress finishes only after the spec; then the video is
// copied into record/ as the one take and timeline.json is written beside it, once.
test('after a filmed spec the video becomes take 0 and timeline.json is written beside it', async () => {
  const out = folder();
  const video = path.join(folder(), 'spec.cy.ts.mp4');
  fs.writeFileSync(video, 'video');
  const seen = [];
  const { handlers } = plugin(
    { CUELINE_RECORD: '1', CUELINE_OUT: out },
    { options: { afterSpec: async (spec, results) => seen.push([spec.name, results.video]) } },
  );

  handlers.task['cueline:recorded']({
    steps: [{ n: 1, startMs: 100, actionEndMs: 200, endMs: 300, marks: [] }],
    cuts: [{ fromMs: 0, toMs: 50 }],
    closedAtMs: 400,
    slateEndedAtMs: 60,
  });
  await handlers['after:spec']({ name: 'spec.cy.ts' }, { video });

  assert.equal(fs.readFileSync(path.join(out, 'record', 'take-0.mp4'), 'utf8'), 'video');
  const timeline = JSON.parse(fs.readFileSync(path.join(out, 'timeline.json'), 'utf8'));
  assert.equal(timeline.takes.length, 1);
  assert.equal(timeline.takes[0].video, 'take-0.mp4');
  assert.equal(timeline.takes[0].closedAtMs, 400);
  assert.equal(timeline.takes[0].slateEndedAtMs, 60);
  assert.deepEqual(timeline.takes[0].cuts, [{ fromMs: 0, toMs: 50 }]);
  assert.equal(timeline.takes[0].steps[0].startMs, 100);

  // The timeline was used up: the next spec, with no story of its own filmed, writes nothing.
  fs.rmSync(path.join(out, 'timeline.json'));
  await handlers['after:spec']({ name: 'other.cy.ts' }, { video: undefined });
  assert.equal(fs.existsSync(path.join(out, 'timeline.json')), false);

  assert.deepEqual(seen, [['spec.cy.ts', video], ['other.cy.ts', undefined]]);
});

// Why: a filmed story with no video (video off, or a browser Cypress cannot record) must fail loudly,
// not leave a timeline with nothing to cut.
test('after a filmed spec with no video the run fails and says why', async () => {
  const out = folder();
  const { handlers } = plugin({ CUELINE_RECORD: '1', CUELINE_OUT: out });
  const recorded = { steps: [], cuts: [], closedAtMs: 10, slateEndedAtMs: undefined };

  handlers.task['cueline:recorded'](recorded);
  await assert.rejects(handlers['after:spec']({ name: 's' }, { video: undefined }), /recorded no video/);

  handlers.task['cueline:recorded'](recorded);
  await assert.rejects(handlers['after:spec']({ name: 's' }, { video: path.join(out, 'gone.mp4') }), /recorded no video/);

  await assert.rejects(handlers['after:spec']({ name: 's' }, undefined), /recorded no video/);
});

// Why: Cypress keeps one after:spec handler per event, so the project's own handler only runs if the
// plugin calls it; an unfilmed run does nothing else there.
test('an unfilmed run only calls the project\'s own after:spec handler', async () => {
  const out = folder();
  const seen = [];
  const { handlers } = plugin({ CUELINE_FRAMES: '1', CUELINE_OUT: out }, { options: { afterSpec: spec => seen.push(spec.name) } });

  handlers.task['cueline:recorded']({ steps: [], cuts: [], closedAtMs: 10, slateEndedAtMs: undefined });
  await handlers['after:spec']({ name: 'a' }, { video: undefined });
  assert.deepEqual(seen, ['a']);
  assert.equal(fs.existsSync(path.join(out, 'timeline.json')), false);

  // And without a handler of the project's there is nothing to call.
  await plugin({})['handlers']['after:spec']({ name: 'b' }, {});
});

// Why: the run is read once, when Cypress loads the config; two kinds of run at once is a mistake of the
// caller and stops the run before any spec.
test('a run told two kinds at once is refused when the plugin is loaded', () => {
  assert.throws(() => plugin({ CUELINE_RECORD: '1', CUELINE_FRAMES: '1', CUELINE_OUT: folder() }), /record and frames/);
});
