// Tests of the launcher's run() in this process: the program it located is started, its exit code is
// handed back, and a program that cannot be started or is not there is a LaunchError that says so. The
// program is a stand-in — a copy of this Node.js under the program's name, told what to do with -e — and
// the platform package is found through the `resolve` the launcher takes, so nothing needs .NET or npm.
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { spawnSync } = require('node:child_process');

const { locate, packageFor, run, LaunchError } = require('../lib/launcher.js');

const here = path.resolve(__dirname, '..');
const wanted = packageFor(process.platform, process.arch);
const unsupported = wanted ? false : `there is no package for ${process.platform}-${process.arch}`;
const made = [];

// Each package holds a copy of Node.js; none is left behind.
test.after(() => {
  for (const root of made) fs.rmSync(root, { recursive: true, force: true });
});

/**
 * A platform package in a folder of its own, and the `locate` options that find it. `program` is what
 * stands where the program goes: a copy of Node.js, a folder (which no system can start), or nothing.
 */
function platformPackage({ program = 'node', version = '0.0.0', mode } = {}) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), 'cueline-run-'));
  made.push(root);
  const bin = path.join(root, 'bin');
  const file = path.join(bin, wanted.executable);
  fs.mkdirSync(bin, { recursive: true });
  fs.writeFileSync(path.join(root, 'package.json'), JSON.stringify({ name: wanted.name, version }));

  if (program === 'node') fs.copyFileSync(process.execPath, file);
  if (program === 'folder') fs.mkdirSync(file);
  if (mode !== undefined) fs.chmodSync(file, mode);

  return { root, file, where: { platform: process.platform, arch: process.arch, resolve: () => path.join(root, 'package.json') } };
}

// Why: the exit code of `cueline render` is what CI reads; the launcher must hand back the program's own,
// and the environment it was given (npx's npm_command and the rest) must reach the program.
test('run hands back the program\'s exit code and gives it the environment', { skip: unsupported }, () => {
  const { where } = platformPackage();
  const env = { ...process.env, CUELINE_TEST_CODE: '7' };

  assert.equal(run(['-e', 'process.exitCode = Number(process.env.CUELINE_TEST_CODE)'], { env, ...where }), 7);
  assert.equal(run(['-e', 'process.exitCode = 0'], where), 0);
  assert.equal(run(['-e', 'process.exit(255)'], where), 255);
});

// Why: a program that is there but cannot be started (a broken download, a file of another platform)
// must be named with the system's reason, not end in a bare stack trace.
test('a program that cannot be started is a LaunchError naming it and the reason', { skip: unsupported }, () => {
  const { file, where } = platformPackage({ program: 'folder' });

  assert.throws(() => run([], where), (error) =>
    error instanceof LaunchError &&
    error.message.startsWith(`cueline: could not start ${file}: `) &&
    /spawnSync/.test(error.message));
});

// Why: a platform package with its program deleted is a broken install; the person needs the folder it
// was looked for in and the command that puts it back, and nothing is started.
test('a platform package without its program is named, with the command that reinstalls it', { skip: unsupported }, () => {
  const { root, file, where } = platformPackage({ program: 'none' });

  assert.throws(() => run([], where), (error) =>
    error instanceof LaunchError &&
    error.message.includes(`${wanted.name} is installed in ${root}, but its program ${file} is missing`) &&
    error.message.includes(`npm install --save-dev ${wanted.name}@0.0.0`));
});

// Why: whatever stops the platform package from resolving, the person gets the install command, and the
// launcher asks for the package's manifest, the one file every installed package has.
test('a platform package that does not resolve is a LaunchError with the install command', () => {
  const asked = [];
  const where = {
    platform: 'linux',
    arch: 'x64',
    resolve: (name) => {
      asked.push(name);
      throw new Error('Cannot find module');
    },
  };

  assert.throws(() => run([], where), (error) =>
    error instanceof LaunchError &&
    error.message.includes('(linux-x64) is not installed: @cueline/cli-linux-x64 is not in node_modules') &&
    error.message.includes('npm install --save-dev @cueline/cli@0.0.0 @cueline/cli-linux-x64@0.0.0'));
  assert.deepEqual(asked, ['@cueline/cli-linux-x64/package.json']);
});

// Why: a half-updated install still runs, but says once, on stderr, which two versions disagree; a
// matching one says nothing.
test('locate warns on stderr about a platform package of another version, and only then', { skip: unsupported }, (t) => {
  const written = [];
  t.mock.method(process.stderr, 'write', (text) => written.push(String(text)));

  const { file, where } = platformPackage({ version: '1.2.3' });
  assert.equal(locate(where), file);
  assert.deepEqual(written, [`cueline: warning: @cueline/cli is 0.0.0 but ${wanted.name} is 1.2.3; install the same version of both.\n`]);

  written.length = 0;
  locate(platformPackage().where);
  assert.deepEqual(written, []);
});

// Why: npm packed on Windows carries no execute bit; the program and the Playwright driver's node beside
// it are made executable before the first run, or nothing starts on Linux and macOS.
test('the program and the Playwright driver\'s node are made executable before the run', { skip: unsupported || (process.platform === 'win32' && 'Windows has no execute bit') }, () => {
  const { root, file, where } = platformPackage({ mode: 0o644 });
  const driver = path.join(root, 'bin', '.playwright', 'node', 'linux-x64');
  fs.mkdirSync(driver, { recursive: true });
  fs.writeFileSync(path.join(driver, 'node'), '');
  fs.chmodSync(path.join(driver, 'node'), 0o600);

  assert.equal(run(['-e', 'process.exitCode = 4'], where), 4);
  assert.equal(fs.statSync(file).mode & 0o777, 0o755);
  assert.equal(fs.statSync(path.join(driver, 'node')).mode & 0o777, 0o755);
});

// Why: a program killed by a signal (Ctrl+C, an out-of-memory kill) must look the same to the caller as if
// it had been run directly: the launcher dies of the same signal rather than exiting with a code. The
// launcher kills itself here, so it runs in a process of its own.
test('a program killed by a signal kills the launcher with the same signal', { skip: unsupported || (process.platform === 'win32' && 'Windows has no signals to pass on') }, () => {
  const { root } = platformPackage();
  const script = `
    const { run } = require(${JSON.stringify(path.join(here, 'lib', 'launcher.js'))});
    const where = { resolve: () => ${JSON.stringify(path.join(root, 'package.json'))} };
    process.exitCode = run(['-e', 'process.kill(process.pid, "SIGTERM")'], where);`;

  const result = spawnSync(process.execPath, ['-e', script], { encoding: 'utf8' });

  assert.equal(result.signal, 'SIGTERM');
  assert.equal(result.status, null);
});
