#!/usr/bin/env node
// Holds a TypeScript project's stories to frozen steps.json files, byte for byte, through the very path
// `cueline render` takes: the project's own "test.command" from cueline.json, run with CUELINE_LIST and
// then CUELINE_DESCRIBE for each story, exactly as the contract (docs/contract) says.
//
//   node scripts/conformance.js <project> <cases> [--every-case] [--write <folder>]
//   node scripts/conformance.js <project> - --write <folder>      (describe only, compare nothing)
//
// <cases> holds one folder per story, named <slug> or <order>-<slug>, each with its steps.json
// (test/conformance/cases is such a folder). --every-case also requires a story for every case. --write
// keeps what the project wrote, as <folder>/<slug>/steps.json, so another project can be held to it.
//
// No dependency beyond Node. Exits 1 when anything differs, naming the first byte that does.
'use strict';

const { spawnSync } = require('node:child_process');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');

/** A reason to stop that is not a difference: thrown, so the scratch folder is still removed. */
class Stop extends Error {}

/** Whether the scratch folder exists yet: before it does, a reason to stop simply exits. */
let started = false;

const args = process.argv.slice(2);
const flag = name => {
  const i = args.indexOf(name);
  if (i < 0) return undefined;
  const [, value] = args.splice(i, 2);
  return value;
};
const everyCase = args.includes('--every-case') ? (args.splice(args.indexOf('--every-case'), 1), true) : false;
const write = flag('--write');
const [projectArg, casesArg] = args;

if (!projectArg || !casesArg) {
  console.error('usage: conformance.js <project> <cases> [--every-case] [--write <folder>]');
  process.exit(2);
}

const project = path.resolve(projectArg);
const cases = casesArg === '-' ? undefined : path.resolve(casesArg);
if (!cases && !write) fail('with no cases to compare against, --write <folder> is the only thing to do.');
if (cases && !fs.existsSync(cases)) fail(`${cases} does not exist.`);
const config = JSON.parse(stripJsonc(fs.readFileSync(path.join(project, 'cueline.json'), 'utf8')));
const test = config.test;

if (!test || !test.command) fail(`${project}/cueline.json has no "test.command".`);

const scratch = fs.mkdtempSync(path.join(os.tmpdir(), 'cueline-conformance-'));
let failures = 0;
let stopped;

try {
  started = true;
  // The listing run: every story the project has.
  const above = path.join(scratch, 'work');
  fs.mkdirSync(above, { recursive: true });
  run(null, { CUELINE_LIST: '1', CUELINE_WORK: above, CUELINE_OUT: above });

  const listed = path.join(above, 'stories.json');
  if (!fs.existsSync(listed)) fail('the listing run wrote no stories.json.');
  const slugs = JSON.parse(fs.readFileSync(listed, 'utf8')).stories.map(s => s.slug).sort();
  if (slugs.length === 0) fail('the listing run listed no story.');

  const frozen = new Map(
    (cases ? fs.readdirSync(cases, { withFileTypes: true }) : [])
      .filter(e => e.isDirectory() && fs.existsSync(path.join(cases, e.name, 'steps.json')))
      .map(e => [e.name.replace(/^\d+-/, ''), path.join(cases, e.name, 'steps.json')]),
  );

  for (const slug of slugs) {
    const expected = frozen.get(slug);
    if (cases && !expected) {
      console.error(`FAIL ${slug}: no case of that slug in ${cases}`);
      failures++;
      continue;
    }

    const work = path.join(above, slug);
    fs.mkdirSync(work, { recursive: true });
    run(slug, { CUELINE_DESCRIBE: '1', CUELINE_STORY: slug, CUELINE_WORK: work, CUELINE_OUT: work });

    const made = path.join(work, 'steps.json');
    if (!fs.existsSync(made)) {
      console.error(`FAIL ${slug}: the describing run wrote no steps.json`);
      failures++;
      continue;
    }

    const b = fs.readFileSync(made);

    if (write) {
      fs.mkdirSync(path.join(write, slug), { recursive: true });
      fs.copyFileSync(made, path.join(write, slug, 'steps.json'));
      console.log(`wrote ${slug}/steps.json (${b.length} bytes)`);
    }

    if (!expected) continue;

    const a = fs.readFileSync(expected);

    if (Buffer.compare(a, b) === 0) {
      console.log(`ok   ${slug}: steps.json is the case's, byte for byte (${b.length} bytes)`);
      continue;
    }

    let at = 0;
    while (at < a.length && at < b.length && a[at] === b[at]) at++;
    const line = a.subarray(0, at).toString('utf8').split('\n').length;
    console.error(`FAIL ${slug}: steps.json differs from ${expected} at byte ${at} (line ${line})`);
    console.error(`  expected: ${JSON.stringify(a.subarray(Math.max(0, at - 40), at + 40).toString('utf8'))}`);
    console.error(`  made:     ${JSON.stringify(b.subarray(Math.max(0, at - 40), at + 40).toString('utf8'))}`);
    failures++;
  }

  if (everyCase) {
    for (const slug of frozen.keys()) {
      if (!slugs.includes(slug)) {
        console.error(`FAIL ${slug}: a case with no story in ${project}`);
        failures++;
      }
    }
  }
} catch (error) {
  if (!(error instanceof Stop)) throw error;
  stopped = error.message;
} finally {
  fs.rmSync(scratch, { recursive: true, force: true });
}

if (stopped) {
  console.error('conformance: ' + stopped);
  process.exit(1);
}

if (failures > 0) {
  console.error(`${failures} failure(s).`);
  process.exit(1);
}

function run(slug, variables) {
  const command = test.command.replaceAll('{story}', slug ?? '').replaceAll('{lang}', '');
  const env = { ...process.env, ...(test.env ?? {}) };

  for (const name of Object.keys(env)) if (name.startsWith('CUELINE_')) delete env[name];
  Object.assign(env, variables, { CUELINE_PROJECT: project });

  const result = spawnSync(command, {
    cwd: test.cwd ? path.resolve(project, test.cwd) : project,
    env,
    shell: true,
    stdio: ['ignore', 'pipe', 'pipe'],
    encoding: 'utf8',
  });

  if (result.status !== 0) {
    process.stderr.write(result.stdout ?? '');
    process.stderr.write(result.stderr ?? '');
    fail(`"${command}" finished with exit code ${result.status}${slug ? ` describing ${slug}` : ' listing the stories'}.`);
  }
}

function fail(message) {
  if (!started) {
    console.error('conformance: ' + message);
    process.exit(1);
  }
  throw new Stop(message);
}

function stripJsonc(text) {
  let out = '';
  for (let i = 0; i < text.length; ) {
    const c = text[i];
    if (c === '"') {
      let j = i + 1;
      while (j < text.length && text[j] !== '"') j += text[j] === '\\' ? 2 : 1;
      out += text.slice(i, j + 1);
      i = j + 1;
    } else if (c === '/' && text[i + 1] === '/') {
      while (i < text.length && text[i] !== '\n') i++;
    } else if (c === '/' && text[i + 1] === '*') {
      const end = text.indexOf('*/', i + 2);
      i = end < 0 ? text.length : end + 2;
    } else {
      out += c;
      i++;
    }
  }
  return out.replace(/,(\s*[}\]])/g, '$1');
}
