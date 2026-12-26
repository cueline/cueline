// Unit tests of what is hidden before text lands in a file, against the built package (npm run build first).
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const crypto = require('node:crypto');

const { hideSecrets, HIDDEN } = require('../dist/core/secrets.js');
const { failureJson, MESSAGE_LIMIT } = require('../dist/core/failure.js');

const CASES = [
  ['{"password":"Tajne-Haslo1"}', 'Tajne-Haslo1'],
  ['{"token":"q7Xk2Lm9Vb4Nc8Zr1Tw6Hy3Pd5"}', 'q7Xk2Lm9Vb4'],
  ['{ "token": "kR3_vXw9-TqLm2ZpN8sJd4HfYb6GcAe1UoIi5rSt7Qk" }', 'vXw9'],
  ['DB_PASSWORD=Tajne-Haslo1', 'Tajne-Haslo1'],
  ['access_token=Xy7Kd93mQpL', 'Xy7Kd93mQpL'],
  ['tool --password Tajne-Haslo1 --verbose', 'Tajne-Haslo1'],
  ['password: P@ssw0rd@contoso-demo.net', 'contoso'],
  ['Authorization: Bearer abcDEF123456ghiJKL789xyz', 'abcDEF123456'],
];

// Why: an exception message quotes what the test typed, and failure.json is kept and sent on.
// This test must not be changed without the owner's consent.
for (const [line, secret] of CASES) {
  test(`hides the secret in: ${line}`, () => {
    const hidden = hideSecrets(line);
    assert.ok(!hidden.includes(secret), hidden);
    assert.ok(hidden.includes(HIDDEN), hidden);

    const json = failureJson(new Error(line), 'a-story', 'en', 'frames', undefined, line, undefined);
    assert.ok(!json.includes(secret), json);
  });
}

// Why: .md and .zip are domains too; a picture's file name is not an address.
// This test must not be changed without the owner's consent.
test('hides addresses at .md and .zip and leaves a picture name', () => {
  assert.equal(hideSecrets('jan@firma-testowa.md'), HIDDEN);
  assert.equal(hideSecrets('jan@firma-testowa.zip'), HIDDEN);
  assert.equal(hideSecrets('frames/st@p-01.png'), 'frames/st@p-01.png');
});

// Why: a key cut in half by the length limit is no longer recognised, so cutting first would leave its
// beginning in failure.json.
// This test must not be changed without the owner's consent.
test('failure.json hides a secret before it cuts a long message', () => {
  // The key starts just short of the limit.
  const message = 'x '.repeat(MESSAGE_LIMIT / 2 - 5) + 'sk_0123456789abcdef0123456789abcdef' + ' y'.repeat(100);
  const { message: kept } = JSON.parse(failureJson(new Error(message), 'a-story', 'en', 'frames', undefined, message, undefined));

  assert.ok(!kept.includes('sk_0'), kept.slice(-60));
  assert.ok(kept.endsWith('…'), kept.slice(-60));
});

// Why: the folder under Users or home is a person's account name, and failure.json is sent on.
// This test must not be changed without the owner's consent.
test('hides the account name in a path into a home folder', () => {
  const paths = [
    ['C:\\Users\\', '\\work\\a.spec.ts'],
    ['/Users/', '/work/a.spec.ts'],
    ['/home/', '/work/a.spec.ts'],
    ['file:///C:/Users/', '/work/a.spec.ts'],
  ];

  for (const [before, after] of paths) {
    assert.equal(hideSecrets(before + 'jkowalski' + after), before + HIDDEN + after);
  }
});

// Why: a shared folder or a build account names no person, and the path is what a fix needs.
// This test must not be changed without the owner's consent.
test('leaves a path into a folder that belongs to no person', () => {
  for (const name of ['runner', 'runneradmin', 'Public', 'Default', 'vscode', 'node', 'root']) {
    for (const path of ['C:\\Users\\' + name + '\\a.ts', '/Users/' + name + '/a.ts', '/home/' + name + '/a.ts']) {
      assert.equal(hideSecrets(path), path);
    }
  }
});

// Why: a word after a _API_KEY name is a key only with a digit, or with a capital after its first
// letter beside small ones, as the .NET tools judge it.
test('hides a mixed-case value after _API_KEY and leaves a capitalised word', () => {
  assert.equal(hideSecrets('X_API_KEY=Changemexx'), 'X_API_KEY=Changemexx');
  assert.equal(hideSecrets('X_API_KEY=ChangeMexx'), 'X_API_KEY=' + HIDDEN);
  assert.equal(hideSecrets('X_API_KEY=changeme1x'), 'X_API_KEY=' + HIDDEN);
});

// Why: an OpenAI, Anthropic or OpenRouter key would be kept in failure.json.
// This test must not be changed without the owner's consent.
test('hides sk- keys and leaves what only looks like one', () => {
  const alnum = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789';
  const random = (length, alphabet = alnum) =>
    Array.from({ length }, () => alphabet[crypto.randomInt(alphabet.length)]).join('');
  const punctuated = (length) => `${random(20)}_${random(20)}-${random(length)}`;
  const keys = [
    'sk-' + random(48),
    'sk-proj-' + punctuated(20),
    'sk-svcacct-' + punctuated(20),
    'sk-admin-' + punctuated(20),
    'sk-ant-api03-' + punctuated(50),
    'sk-ant-admin01-' + punctuated(50),
    'sk-or-v1-' + random(64, '0123456789abcdef'),
  ];

  for (const key of keys) assert.equal(hideSecrets(`used ${key} here`), `used ${HIDDEN} here`);

  for (const text of ['sk-learn', 'sk-proj-short', 'task-' + random(24)]) assert.equal(hideSecrets(text), text);
});

// Why: a password typed by a test has no label in Playwright's call log and would be kept.
// This test must not be changed without the owner's consent.
test('hides what was typed and keeps the call', () => {
  const cases = [
    [String.raw`locator.fill("s3cret")`, `locator.fill("${HIDDEN}")`],
    [String.raw`page.fill('#x', "va\"lue")`, `page.fill('#x', "${HIDDEN}")`],
    [String.raw`fill('it\'s')`, `fill('${HIDDEN}')`],
    ['locator.type("s3cret")', `locator.type("${HIDDEN}")`],
    ['keyboard.type("s3cret")', `keyboard.type("${HIDDEN}")`],
    ['locator.pressSequentially("s3cret")', `locator.pressSequentially("${HIDDEN}")`],
    ["keyboard.insertText('x y')", `keyboard.insertText('${HIDDEN}')`],
    ["page.fill('#x','v',{timeout:5})", `page.fill('#x','${HIDDEN}',{timeout:5})`],
    ['fill("")', 'fill("")'],
    ["  - waiting for locator('#pass')", "  - waiting for locator('#pass')"],
  ];

  for (const [line, expected] of cases) assert.equal(hideSecrets(line), expected);
});
