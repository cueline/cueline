// Tests of the npm launcher: which platform package it picks, and that a run of the program behind it
// looks to the caller exactly like a run of the program itself. The program here is a stand-in — a copy
// of this Node.js, under the program's name, that runs a small script — so nothing needs .NET or a build.
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { spawnSync } = require('node:child_process');

const { locate, packageFor, supported, LaunchError } = require('../lib/launcher.js');

const here = path.resolve(__dirname, '..');
const key = `${process.platform}-${process.arch}`;
const made = [];

// Each project holds a copy of Node.js; none is left behind.
test.after(() => {
  for (const root of made) fs.rmSync(root, { recursive: true, force: true });
});

/** A project with @cueline/cli in node_modules and, unless told otherwise, the platform package beside it. */
function project({ platformPackage = true, platformVersion = '0.0.0' } = {}) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), 'cueline-cli-'));
  made.push(root);
  const cli = path.join(root, 'node_modules', '@cueline', 'cli');

  for (const each of ['bin', 'lib']) fs.cpSync(path.join(here, each), path.join(cli, each), { recursive: true });
  for (const each of ['package.json', 'platforms.json']) fs.copyFileSync(path.join(here, each), path.join(cli, each));

  if (platformPackage) {
    const wanted = packageFor(process.platform, process.arch);
    const folder = path.join(root, 'node_modules', ...wanted.name.split('/'));
    fs.mkdirSync(path.join(folder, 'bin'), { recursive: true });
    fs.writeFileSync(path.join(folder, 'package.json'), JSON.stringify({ name: wanted.name, version: platformVersion }));
    fs.copyFileSync(process.execPath, path.join(folder, 'bin', wanted.executable));
  }

  // What the stand-in program runs: says what it was given, then exits with the code it was asked for.
  fs.writeFileSync(
    path.join(root, 'program.js'),
    `let stdin = '';
     process.stdin.on('data', (d) => (stdin += d));
     process.stdin.on('end', () => {
       process.stdout.write(JSON.stringify({ args: process.argv.slice(2), launcher: process.env.npm_command, stdin }));
       process.stderr.write('to stderr');
       process.exitCode = Number(process.argv[2]);
     });`);

  return root;
}

function cueline(root, args, { input = '', env = {} } = {}) {
  const clean = { ...process.env };
  delete clean.npm_command;

  return spawnSync(process.execPath, [path.join(root, 'node_modules', '@cueline', 'cli', 'bin', 'cueline.js'), ...args], {
    input,
    encoding: 'utf8',
    env: { ...clean, ...env },
  });
}

// Why: the platform packages are the standalone programs release.yml builds; a platform added to one
// and not the other is a package nobody can fill, or a program nobody can install from npm.
test('there is a package for every platform release.yml builds the standalone program for, and no other', () => {
  const workflow = fs.readFileSync(path.join(here, '..', '..', '.github', 'workflows', 'release.yml'), 'utf8');
  const built = [...workflow.matchAll(/rid:\s*([\w-]+)\s*\}/g)].map((m) => m[1]).sort();
  const packaged = supported().map((each) => packageFor(...each.split('-')).rid).sort();

  assert.deepEqual(packaged, built);
});

// Why: npm installs the platform package by "os" and "cpu", which are Node's process.platform and
// process.arch; the launcher must look for the same name npm installed.
test('picks the package named after Node\'s platform and processor', () => {
  assert.equal(packageFor('win32', 'x64').name, '@cueline/cli-win32-x64');
  assert.equal(packageFor('win32', 'x64').executable, 'cueline.exe');
  assert.equal(packageFor('linux', 'x64').name, '@cueline/cli-linux-x64');
  assert.equal(packageFor('darwin', 'arm64').name, '@cueline/cli-darwin-arm64');
  assert.equal(packageFor('darwin', 'x64').executable, 'cueline');
  assert.equal(packageFor('linux', 'arm64'), null);

  const asked = [];
  const program = locate({
    platform: process.platform,
    arch: process.arch,
    resolve: (name) => {
      asked.push(name);
      return path.join(project(), 'node_modules', ...packageFor(process.platform, process.arch).name.split('/'), 'package.json');
    },
  });

  assert.deepEqual(asked, [`@cueline/cli-${key}/package.json`]);
  assert.equal(path.basename(program), packageFor(process.platform, process.arch).executable);
});

// Why: a platform with no package must say so and name the ways that do work, not fail on a missing file.
test('a platform without a package is named, with the ones there are', () => {
  assert.throws(() => locate({ platform: 'freebsd', arch: 'x64' }), (error) =>
    error instanceof LaunchError &&
    error.message.includes('freebsd-x64') &&
    error.message.includes('win32-x64, linux-x64, darwin-arm64, darwin-x64'));
});

// Why: npm leaves optional dependencies out with --omit=optional or a lock file from another platform;
// the person then needs the exact command that brings the program back.
test('a platform package npm left out is named, with the command that installs it', () => {
  const result = cueline(project({ platformPackage: false }), ['--version']);

  assert.equal(result.status, 1);
  assert.match(result.stderr, new RegExp(`@cueline/cli-${key} is not in node_modules`));
  assert.match(result.stderr, new RegExp(`npm install --save-dev @cueline/cli@0\\.0\\.0 @cueline/cli-${key}@0\\.0\\.0`));
  assert.equal(result.stdout, '');
});

// Why: the launcher is invisible: every argument (spaces, quotes, empty ones) arrives unchanged, stdin
// reaches the program, its stdout and stderr reach the caller, and its exit code is the launcher's.
test('passes arguments, stdin, stdout, stderr and the exit code through unchanged', () => {
  const root = project();
  const args = [path.join(root, 'program.js'), '3', 'render', 'with space', '"quoted"', '', 'zażółć'];
  const result = cueline(root, args, { input: 'from stdin' });

  assert.equal(result.status, 3);
  assert.equal(result.stderr, 'to stderr');
  const seen = JSON.parse(result.stdout);
  assert.deepEqual(seen.args, args.slice(1));
  assert.equal(seen.stdin, 'from stdin');

  assert.equal(cueline(root, [path.join(root, 'program.js'), '0']).status, 0);
});

// Why: the program's hints say "npx cueline doctor" when npx started it and "cueline doctor" otherwise;
// npx says so in npm_command=exec, which has to reach the program as npm set it.
test('hands npm_command to the program as npm set it', () => {
  const root = project();
  const launcher = (env) => JSON.parse(cueline(root, [path.join(root, 'program.js'), '0'], { env }).stdout).launcher;

  assert.equal(launcher({ npm_command: 'exec' }), 'exec');
  assert.equal(launcher({ npm_command: 'run-script' }), 'run-script');
  assert.equal(launcher({}), undefined);
});

// Why: a launcher and a program of different versions is a half-updated install; it still runs, but says so.
test('a platform package of another version runs, with a warning', () => {
  const root = project({ platformVersion: '9.9.9' });
  const result = cueline(root, [path.join(root, 'program.js'), '0']);

  assert.equal(result.status, 0);
  assert.match(result.stderr, /@cueline\/cli is 0\.0\.0 but @cueline\/cli-[\w-]+ is 9\.9\.9/);
});
