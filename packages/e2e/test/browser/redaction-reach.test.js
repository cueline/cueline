// How far covering reaches, in a real headless Chromium, against the built package (npm run build
// first). Apart from test/*.test.js because these need a browser:
//   node --test test/browser/redaction-reach.test.js
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { spawnSync } = require('node:child_process');

const { chromium } = require('@playwright/test');
const { Redaction } = require('../../dist/index.js');
const { Redactor } = require('../../dist/playwright/redactor.js');

const RED = [255, 0, 0];
const SECRET =
  '<p id="secret" style="position:absolute;left:100px;top:100px;margin:0;font:40px monospace;background:#fff;color:#000">alice@example.com</p>';
const LOOK = { style: 'box', color: '#ff0000', selectors: [], patterns: [] };

let browser;
test.before(async () => { browser = await chromium.launch(); });
test.after(async () => { await browser.close(); });

const nextFrame = page =>
  page.evaluate(() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(() => r()))));

/** One pixel of a PNG, read by drawing it on a canvas. */
async function pixel(png, x, y) {
  const reader = await browser.newPage();
  try {
    return await reader.evaluate(async ([data, px, py]) => {
      const img = new Image();
      img.src = 'data:image/png;base64,' + data;
      await img.decode();
      const canvas = document.createElement('canvas');
      canvas.width = img.width;
      canvas.height = img.height;
      const g = canvas.getContext('2d');
      g.drawImage(img, 0, 0);
      return Array.from(g.getImageData(px, py, 1, 1).data).slice(0, 3);
    }, [png.toString('base64'), x, y]);
  } finally {
    await reader.close();
  }
}

// Why: a payment form in a frame is usually loaded before the step that asks to cover it.
// This test must not be changed without the owner's consent.
test('a cover added by a step reaches a frame already loaded', async t => {
  const context = await browser.newContext();
  const page = await context.newPage();
  const redactor = new Redactor({ ...LOOK, selectors: ['#account'] });
  t.after(async () => { await redactor.stop(); await context.close(); });

  await page.route('http://atlas.test/**', route => route.fulfill({
    contentType: 'text/html',
    body: route.request().url().endsWith('/form')
      ? '<body style="margin:0">' + SECRET + '<p id="account" style="position:absolute;left:100px;top:200px;margin:0;font:40px monospace">12345678</p></body>'
      : '<body style="margin:0"><iframe src="/form" style="border:0;width:800px;height:400px"></iframe></body>',
  }));

  await redactor.open(page);
  await page.goto('http://atlas.test/');
  const frame = page.frameLocator('iframe');
  await frame.locator('#secret').waitFor();
  await nextFrame(page);

  const centre = async locator => {
    const box = await locator.boundingBox();
    return pixel(await page.screenshot(), Math.trunc(box.x + 3), Math.trunc(box.y + 3));
  };

  assert.deepEqual(await centre(frame.locator('#account')), RED, "the project's own cover is in the frame");

  await redactor.add([Redaction.selector('#secret')]);
  await nextFrame(page);

  assert.deepEqual(await centre(frame.locator('#secret')), RED, "the step's cover must be in the frame too");
});

// Why: a selector the page cannot read covers nothing; it is warned about, and the recording goes on.
// This test must not be changed without the owner's consent.
test('an unreadable selector is recorded with its origin and the others still cover', async t => {
  const context = await browser.newContext();
  const page = await context.newPage();
  const redactor = new Redactor(LOOK);
  t.after(async () => { await redactor.stop(); await context.close(); });

  await page.setContent(SECRET);
  await redactor.open(page);

  await redactor.add([Redaction.selector('#secret'), Redaction.selector('p[[')], 'step 2');
  await nextFrame(page);

  assert.deepEqual(redactor.unreadSelectors, [{ selector: 'p[[', from: 'step 2' }]);
  const box = await page.locator('#secret').boundingBox();
  assert.deepEqual(await pixel(await page.screenshot(), Math.trunc(box.x + 3), Math.trunc(box.y + 3)), RED);
});

// Why: no script runs in a frame sandboxed without scripts; only a cover over the whole frame hides what it shows.
// This test must not be changed without the owner's consent.
test('a frame sandboxed without scripts is covered whole and warned about', async t => {
  const context = await browser.newContext();
  const page = await context.newPage();
  const redactor = new Redactor({ ...LOOK, patterns: ['email'] });
  t.after(async () => { await redactor.stop(); await context.close(); });

  await page.route('http://atlas.test/**', route => route.fulfill({
    contentType: 'text/html',
    body: route.request().url().endsWith('/ad')
      ? '<body style="margin:0">' + SECRET + '</body>'
      : '<body style="margin:0"><iframe id="ad" src="/ad" sandbox style="border:0;width:800px;height:400px"></iframe></body>',
  }));

  await redactor.open(page);
  await page.goto('http://atlas.test/');
  await page.frameLocator('iframe').locator('#secret').waitFor();
  await nextFrame(page);

  assert.deepEqual(await pixel(await page.screenshot(), 103, 103), RED);
  for (let i = 0; i < 100 && redactor.warnings.length === 0; i++) await new Promise(r => setTimeout(r, 50));
  assert.equal(redactor.warnings.length, 1);
  assert.match(redactor.warnings[0], /^the frame iframe#ad on \/ is sandboxed without "allow-scripts"/);
});

// Why: an address shown as a hint or as the chosen option of a list is as readable as one in the text.
// This test must not be changed without the owner's consent.
for (const [what, field] of [
  ['placeholder', '<input id="field" placeholder="alice@example.com">'],
  ['selected option', '<select id="field"><option>nobody</option><option selected>alice@example.com</option></select>'],
]) {
  test(`a field showing an address as its ${what} is covered`, async t => {
    const context = await browser.newContext();
    const page = await context.newPage();
    const redactor = new Redactor({ ...LOOK, patterns: ['email'] });
    t.after(async () => { await redactor.stop(); await context.close(); });

    await page.setContent('<div style="position:absolute;left:100px;top:100px">' + field + '</div>');
    await redactor.open(page);
    await nextFrame(page);

    const box = await page.locator('#field').boundingBox();
    assert.deepEqual(await pixel(await page.screenshot(), Math.trunc(box.x + 3), Math.trunc(box.y + 3)), RED);
  });
}

// Why: failure.png leaves the browser whatever kind of run took it, the measuring one included.
// This test must not be changed without the owner's consent.
for (const kind of ['FRAMES', 'MEASURE']) {
  test(`failure.png of a ${kind.toLowerCase()} run is covered`, async t => {
    const folder = fs.mkdtempSync(path.join(os.tmpdir(), 'cueline-failure-'));
    t.after(() => fs.rmSync(folder, { recursive: true, force: true }));

    const root = path.resolve(__dirname, '..', '..');
    const quoted = file => JSON.stringify(path.join(root, file));

    fs.writeFileSync(path.join(folder, 'cueline.json'), JSON.stringify({ look: { redact: { selectors: ['#secret'], color: '#ff0000' } } }));
    fs.writeFileSync(path.join(folder, 'playwright.config.js'), `module.exports = { testDir: __dirname, reporter: 'line' };\n`);
    fs.writeFileSync(path.join(folder, 'leaking.spec.js'), `
const { test } = require(${quoted('node_modules/@playwright/test')});
const { story, Step } = require(${quoted('dist/playwright/index.js')});

story(test, 'Leaking', {}, ({ page }) => [
  Step.do(async () => {
    await page.setContent(${JSON.stringify('<body style="margin:0">' + SECRET + '</body>')});
    throw new Error('the step fails on purpose');
  }).cue('en', 'The account.'),
]);
`);

    const env = {
      ...process.env,
      [`CUELINE_${kind}`]: '1',
      CUELINE_STORY: 'leaking',
      CUELINE_PROJECT: folder,
      CUELINE_WORK: path.join(folder, 'work'),
      CUELINE_OUT: path.join(folder, 'out'),
    };
    fs.mkdirSync(env.CUELINE_WORK);

    const run = spawnSync(
      process.execPath,
      [path.join(root, 'node_modules/@playwright/test/cli.js'), 'test', '--config', path.join(folder, 'playwright.config.js')],
      { cwd: folder, env, encoding: 'utf8', timeout: 60_000 },
    );

    const picture = path.join(env.CUELINE_OUT, 'failure.png');
    assert.ok(fs.existsSync(picture), `no failure.png:\n${run.stdout}\n${run.stderr}`);
    assert.deepEqual(await pixel(fs.readFileSync(picture), 103, 103), RED);
  });
}
