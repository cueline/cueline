// Unit tests of the contract files a run writes about its timing and pictures (core/timeline), against
// the built package (npm run build first). The cases core.test.js already covers are not repeated here.
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');

const {
  timelineJson,
  stillsJson,
  redactionsJson,
  storiesJson,
  insetFileFor,
  stillFileFor,
  controlFileFor,
  controlCrop,
  HUMAN,
  FAST,
  FRAMES,
} = require('../dist/core/timeline.js');
const { CONTRACT_VERSION } = require('../dist/core/story.js');

const step = (n, startMs, more = {}) => ({ n, startMs, actionEndMs: startMs + 10, endMs: startMs + 20, marks: [], ...more });

// Why: a step's inset is cut beside timeline.json under a name cueline render derives from the step
// number; its highlight is rounded like marks, and a density of 1 (or within a rounding of it) is left out
// as the .NET SDK leaves it out.
test('an inset is written with its file, size, rounded highlight and a density only when it is not 1', () => {
  const steps = [
    step(1, 0, { inset: { width: 400, height: 300, highlight: { x: 1.4, y: 2.6, w: -3, h: 4.5 }, density: 2.34567 } }),
    step(2, 100, { inset: { width: 400, height: 300, density: 1.0004 } }),
    step(3, 200, { inset: { width: 400, height: 300 } }),
    step(4, 300),
  ];
  const [take] = JSON.parse(timelineJson(steps, [], [{ n: 0, video: 'a.webm', startedAtMs: 0, closedAtMs: 1000, slateEndedAtMs: undefined }])).takes;

  assert.deepEqual(take.steps[0].inset, { file: 'insets/step-01.png', width: 400, height: 300, highlight: { x: 1, y: 3, w: 0, h: 5 }, density: 2.346 });
  assert.deepEqual(take.steps[1].inset, { file: 'insets/step-02.png', width: 400, height: 300 });
  assert.deepEqual(take.steps[2].inset, { file: 'insets/step-03.png', width: 400, height: 300 });
  assert.equal(take.steps[3].inset, undefined);
  assert.equal(take.slateEndedAtMs, undefined);
});

// Why: a take holds the steps that start while it is open — from its start, up to but not at its close —
// and a cut wholly outside it, or touching it at one instant, is not part of it.
test('a take holds only the steps and cuts within it', () => {
  const steps = [step(1, 999), step(2, 1000), step(3, 1999), step(4, 2000)];
  const cuts = [{ fromMs: 0, toMs: 1000 }, { fromMs: 2000, toMs: 2500 }, { fromMs: 1500, toMs: 1600 }];
  const [take] = JSON.parse(timelineJson(steps, cuts, [{ n: 3, video: undefined, startedAtMs: 1000, closedAtMs: 2000, slateEndedAtMs: 1100 }])).takes;

  assert.equal(take.n, 3);
  assert.equal(take.video, undefined);
  assert.equal(take.closedAtMs, 1000);
  assert.deepEqual(take.steps.map(s => s.n), [2, 3]);
  assert.deepEqual(take.steps[1], { n: 3, startMs: 999, actionEndMs: 1009, endMs: 1019 });
  assert.deepEqual(take.cuts, [{ fromMs: 500, toMs: 600 }]);
});

// Why: cueline render checks the contract version of every file it reads, and the guide finds each
// still by the file and control the run recorded for it.
test('stills, redactions and stories carry the contract version and what the run gave them', () => {
  const stills = JSON.parse(stillsJson([step(1, 0, { still: { file: 'stills/step-01.png', control: 'stills/step-01-control.png' } }), step(2, 0)]));
  assert.equal(stills.cueline, CONTRACT_VERSION);
  assert.deepEqual(stills.steps, [{ n: 1, file: 'stills/step-01.png', control: 'stills/step-01-control.png' }, { n: 2 }]);

  assert.deepEqual(JSON.parse(redactionsJson(3)), { cueline: CONTRACT_VERSION, places: 3 });

  const entries = [{ slug: 'a' }];
  const stories = JSON.parse(storiesJson(entries));
  assert.deepEqual(stories, { cueline: CONTRACT_VERSION, stories: [{ slug: 'a' }] });
});

// Why: the file names are the .NET SDK's, padded to two digits so they sort in step order.
test('inset, still and control files are named by the two-digit step number', () => {
  assert.equal(insetFileFor(3), 'insets/step-03.png');
  assert.equal(stillFileFor(12), 'stills/step-12.png');
  assert.equal(controlFileFor(7), 'stills/step-07-control.png');
  assert.equal(stillFileFor(100), 'stills/step-100.png');
});

// Why: the crop is clamped to the screen, takes room from the larger side of what was touched, and there
// is no crop of a screen with no size.
test('the control crop stays on the screen and needs a screen', () => {
  assert.deepEqual(controlCrop([{ x: 5, y: 5, w: 10, h: 10 }], 1280, 720), { x: 0, y: 0, w: 39, h: 39 });
  assert.deepEqual(controlCrop([{ x: 1260, y: 700, w: 30, h: 30 }], 1280, 720), { x: 1236, y: 676, w: 44, h: 44 });
  assert.deepEqual(controlCrop([{ x: 100, y: 100, w: 10, h: 10 }, { x: 300, y: 120, w: 10, h: 10 }], 1280, 720), { x: 48, y: 48, w: 314, h: 134 });
  assert.equal(controlCrop([{ x: 0, y: 0, w: 10, h: 10 }], 0, 720), undefined);
  assert.equal(controlCrop([{ x: 0, y: 0, w: 10, h: 10 }], 1280, -1), undefined);
});

// Why: the tempos are the .NET SDK's Tempo.Human and Tempo.Fast; a frames-only run is Fast with a cursor
// that still travels, so it is drawn where a film would draw it.
test('the tempos are the .NET SDK\'s', () => {
  assert.deepEqual(HUMAN, { typingDelayMs: 37, cursorTravelMs: 400, pauseAfterStepMs: 300, scrollMs: 450 });
  assert.deepEqual(FAST, { typingDelayMs: 15, cursorTravelMs: 0, pauseAfterStepMs: 0, scrollMs: 0 });
  assert.deepEqual(FRAMES, { ...FAST, cursorTravelMs: 1 });
});
