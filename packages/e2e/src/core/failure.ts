/**
 * Where a story stopped, when a run asked for by the command line failed on a step: `failure.json` in
 * CUELINE_OUT, the .NET SDK's FailureDocument field for field, so `cueline mcp`'s `render` and
 * `read_report` hand an agent the same structured failure whichever SDK the story is written with.
 *
 * The test runner already prints the error, among everything else it prints. This file says the same
 * thing in a shape that needs no reading of a log: which step, what it was meant to say, what it was
 * looking for, where in the project's own code, and what the page looked like at that moment.
 */
import { toJson, type JsonValue } from './json';
import type { RunKind } from './contract';
import type { Step } from './step';
import { CONTRACT_VERSION } from './story';
import { hideSecrets } from './secrets';

/** Name this file always has, in the run's own folder. */
export const FAILURE_FILE = 'failure.json';

/** Name of the picture of the page, beside it. */
export const FAILURE_SCREENSHOT = 'failure.png';

/** The longest message kept: Playwright's call log can run to pages, and the top says what matters. */
export const MESSAGE_LIMIT = 4000;

/** The step a run stopped on: its number (none off camera), its place in the story's list from 1, and the step. */
export interface FailedStep {
  n: number | undefined;
  position: number;
  step: Step;
}

/** Whether a run of this kind leaves `failure.json` behind: one asked for by the command line, not a plain test run. */
export function reportsFailure(kind: RunKind): kind is 'measure' | 'record' | 'frames' {
  return kind === 'measure' || kind === 'record' || kind === 'frames';
}

/**
 * `failure.json`: the step the run stopped on, when it stopped on one, and what the error says.
 *
 * @param error What the run threw.
 * @param failed The step, or undefined when the run stopped outside every step.
 * @param message The error's message as thrown, before Cueline added where it was thrown.
 * @param screenshot The picture of the page, relative to the run's folder, or undefined.
 */
export function failureJson(
  error: unknown,
  slug: string,
  language: string | undefined,
  run: 'measure' | 'record' | 'frames',
  failed: FailedStep | undefined,
  message: string,
  screenshot: string | undefined,
): string {
  const cue: Record<string, JsonValue> = {};
  if (failed) for (const l of failed.step.languages) cue[l] = failed.step.cuesFor(l).join(' ');

  // Hidden before it is cut: a secret cut in half is no longer recognised.
  const said = hideSecrets(message);
  const kept = said.length > MESSAGE_LIMIT ? said.slice(0, MESSAGE_LIMIT) + ' …' : said;
  const locator = locatorIn(message);

  return toJson({
    cueline: CONTRACT_VERSION,
    slug,
    language,
    run,
    step: failed?.n,
    position: failed?.position ?? 0,
    kind: failed ? kindName(failed.step) : 'unknown',
    cue,
    exception: errorName(error),
    message: kept,
    locator: locator === undefined ? undefined : hideSecrets(locator),
    source: sourceOf(error).map(hideSecrets),
    screenshot,
  });
}

/** The message of whatever was thrown. */
export function messageOf(error: unknown): string {
  return error instanceof Error ? error.message : String(error);
}

/** What was thrown, named as the error names itself (`TimeoutError`, `Error`). */
function errorName(error: unknown): string {
  if (error instanceof Error) return error.name || error.constructor?.name || 'Error';
  return typeof error;
}

function kindName(step: Step): string {
  return step.kind === 'offCamera' ? 'off-camera' : step.kind;
}

/**
 * What the step was waiting for, when the message says: Playwright ends a timeout with a call log
 * whose `waiting for …` line names the locator, written as the code wrote it; an `expect` names it
 * on a `Locator:` line.
 */
export function locatorIn(message: string): string | undefined {
  const waiting = /waiting for (?<what>[^\r\n]+)/.exec(message);
  if (waiting) return waiting.groups!.what.trim();

  const named = /(?:[Ll]ocator|[Gg]etBy[A-Za-z]+)\((?:[^()]|\([^()]*\))*\)/.exec(message);
  return named ? named[0] : undefined;
}

/**
 * Where in the project's own code the error came from, nearest first, as `file:line` — at most five.
 * Frames of Cueline, Playwright, Cypress, other packages and Node itself are left out: what is left is
 * the story and its page objects, which is where a fix goes.
 */
export function sourceOf(error: unknown): string[] {
  const found: string[] = [];

  for (let current: unknown = error; current instanceof Error; current = (current as Error & { cause?: unknown }).cause) {
    for (const line of (current.stack ?? '').split(/\r?\n/)) {
      const frame = /^\s*at (?:.*? \()?(?<file>.+?):(?<line>\d+):\d+\)?\s*$/.exec(line);
      if (!frame) continue;

      // file:///C:/… is C:/…, file:///home/… is /home/….
      const file = frame.groups!.file.replace(/^file:\/\//, '').replace(/^\/(?=[A-Za-z]:)/, '');
      if (foreign(file)) continue;

      const at = `${file}:${frame.groups!.line}`;
      if (!found.includes(at)) found.push(at);
      if (found.length === 5) return found;
    }
  }

  return found;
}

function foreign(file: string): boolean {
  const path = file.replace(/\\/g, '/');
  return (
    path.startsWith('node:') ||
    path.includes('/node_modules/') ||
    path.includes('<anonymous>') ||
    path.includes('/packages/e2e/dist/') ||
    path.includes('/@cueline/e2e/')
  );
}
