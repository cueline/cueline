// Finds the standalone cueline program of this machine's platform and runs it in place of this process.
//
// The program itself is not in @cueline/cli: each platform has its own package (@cueline/cli-win32-x64,
// -linux-x64, -darwin-arm64, -darwin-x64), and @cueline/cli names all of them as optional dependencies
// with "os" and "cpu", so npm installs only the one this machine can run. Nothing is downloaded here, at
// install or at run time: the program is already in node_modules, or the install left it out and the
// error says how to get it back. A local npm registry is enough.
'use strict';

const fs = require('node:fs');
const path = require('node:path');
const { spawnSync } = require('node:child_process');

const PLATFORMS = require('../platforms.json');
const SELF = require('../package.json');

/** The npm package that holds the program for a platform and processor, or null when there is none. */
function packageFor(platform, arch) {
  const key = `${platform}-${arch}`;
  return Object.hasOwn(PLATFORMS, key) ? { name: `@cueline/cli-${key}`, ...PLATFORMS[key] } : null;
}

/** Every platform there is a package for, as "win32-x64" etc. */
function supported() {
  return Object.keys(PLATFORMS);
}

class LaunchError extends Error {}

/**
 * The path of the program for this platform. `resolve` is require.resolve; tests hand in their own.
 * Throws a LaunchError that says what to do when the platform has no package or npm left it out.
 */
function locate({ platform = process.platform, arch = process.arch, resolve = require.resolve } = {}) {
  const wanted = packageFor(platform, arch);

  if (!wanted) {
    throw new LaunchError(
      `cueline: there is no cueline program for ${platform}-${arch} in npm.\n` +
        `The npm package has one for ${supported().join(', ')}.\n` +
        'On another platform, use the .NET tool (dotnet tool install --global Cueline.Cli) or build the ' +
        'standalone program from the source (tools/standalone/publish.sh).');
  }

  let manifest;
  try {
    manifest = resolve(`${wanted.name}/package.json`);
  } catch {
    throw new LaunchError(
      `cueline: the program for this platform (${platform}-${arch}) is not installed: ${wanted.name} is not in node_modules.\n` +
        `It comes with @cueline/cli as an optional dependency, and npm leaves it out when optional dependencies are\n` +
        `turned off (--omit=optional, --no-optional) or when package-lock.json was made on another platform.\n` +
        `Install it with: npm install --save-dev @cueline/cli@${SELF.version} ${wanted.name}@${SELF.version}`);
  }

  const folder = path.dirname(manifest);
  const program = path.join(folder, 'bin', wanted.executable);

  if (!fs.existsSync(program)) {
    throw new LaunchError(
      `cueline: ${wanted.name} is installed in ${folder}, but its program ${program} is missing.\n` +
        `Reinstall it: npm install --save-dev ${wanted.name}@${SELF.version}`);
  }

  const version = JSON.parse(fs.readFileSync(manifest, 'utf8')).version;
  if (version !== SELF.version) {
    process.stderr.write(
      `cueline: warning: @cueline/cli is ${SELF.version} but ${wanted.name} is ${version}; ` +
        'install the same version of both.\n');
  }

  return program;
}

/**
 * npm packed on Windows carries no execute bit: the program and the Playwright driver's node are made
 * executable the first time they run, when the folder can be written to.
 */
function makeExecutable(program) {
  if (process.platform === 'win32') return;

  const node = path.join(path.dirname(program), '.playwright', 'node');
  const candidates = [program];
  if (fs.existsSync(node)) {
    for (const each of fs.readdirSync(node)) candidates.push(path.join(node, each, 'node'));
  }

  for (const file of candidates) {
    try {
      const mode = fs.statSync(file).mode;
      if ((mode & 0o111) !== 0o111) fs.chmodSync(file, mode | 0o755);
    } catch {
      // Not there, or read-only: the run says so itself if it matters.
    }
  }
}

/**
 * Runs the program with these arguments on this process's stdin, stdout and stderr, and returns its
 * exit code; a program killed by a signal kills this process with the same signal. The environment is
 * handed on unchanged: npx's npm_command=exec is how the program knows to say "npx --no-install cueline doctor".
 */
function run(args, { env = process.env, ...where } = {}) {
  const program = locate(where);
  makeExecutable(program);

  const result = spawnSync(program, args, { stdio: 'inherit', env });

  if (result.error) throw new LaunchError(`cueline: could not start ${program}: ${result.error.message}`);

  if (result.signal) {
    process.kill(process.pid, result.signal);
    return 1;
  }

  return result.status ?? 1;
}

module.exports = { LaunchError, locate, packageFor, run, supported };
