#!/usr/bin/env node
// cueline from npm: runs the standalone program of this platform with the same arguments, stdin,
// stdout and exit code. See lib/launcher.js.
'use strict';

const { LaunchError, run } = require('../lib/launcher.js');

try {
  process.exitCode = run(process.argv.slice(2));
} catch (error) {
  if (!(error instanceof LaunchError)) throw error;
  process.stderr.write(`${error.message}\n`);
  process.exitCode = 1;
}
