import { createHash } from 'node:crypto';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';

import type { RunEnvironment } from '../core/contract';
import { reportsFailure } from '../core/failure';
import type { JsonValue } from '../core/json';
import type { ConfigScope } from '../core/layers';
import { actionsFrom, narrationFrom, parseProject, type ProjectSettings } from '../core/project';
import { storiesJson } from '../core/timeline';

/** Every contract file: UTF-8 without a byte order mark, `\n` only. */
export function writeText(folder: string, name: string, text: string): string {
  fs.mkdirSync(folder, { recursive: true });
  const file = path.join(folder, name);
  fs.writeFileSync(file, text.replace(/\r\n/g, '\n'), { encoding: 'utf8' });
  return file;
}

/** Writes bytes, making the folder first. */
export function writeBytes(file: string, bytes: Uint8Array): void {
  fs.mkdirSync(path.dirname(file), { recursive: true });
  fs.writeFileSync(file, bytes);
}

/** Deletes the files of a folder whose names match, leaving the folder. */
export function clear(folder: string, pattern: RegExp): void {
  if (!fs.existsSync(folder)) return;
  for (const name of fs.readdirSync(folder)) if (pattern.test(name)) fs.rmSync(path.join(folder, name), { force: true });
}

/**
 * Gets this run's folder ready: what the run is about to write is cleared from the last run's, so no
 * stale take, picture, count or failure is read as this one's. Returns what the run plays to: how long
 * each step's sentence is (a filmed run) and how long each action took when measured (any run but the
 * measurement itself).
 */
export function prepareOut(environment: RunEnvironment): {
  narration: Map<number, number> | undefined;
  actions: Map<number, number> | undefined;
} {
  const { kind, out, work } = environment;

  if (kind === 'record') {
    clear(path.join(out!, 'record'), /\.(mp4|webm)$/i);
    clear(path.join(out!, 'insets'), /^step-.*\.png$/i);
  }
  if (kind === 'frames') clear(path.join(out!, 'stills'), /^step-.*\.png$/i);
  // A run that covers nothing must never report the last one's count.
  if (kind === 'record' || kind === 'frames') clear(out!, /^redactions\.json$/);
  // Nor may a run that succeeds report the last one's failure.
  if (reportsFailure(kind)) clear(out!, /^failure\.(json|png)$/);

  return {
    narration: kind === 'record' && work ? readNarration(work, environment.language) : undefined,
    actions: kind !== 'measure' && work ? readActions(work) : undefined,
  };
}

/**
 * cueline.json of the project as a story is recorded with it — its line and its own settings laid
 * over the file — or the defaults, with the story's settings over them, when there is no file.
 */
export function readSettings(project: string | undefined, scope: ConfigScope = {}): ProjectSettings {
  const file = project ? path.join(project, 'cueline.json') : undefined;
  return parseProject(file && fs.existsSync(file) ? fs.readFileSync(file, 'utf8') : '{}', scope);
}

/** The SHA-256 of steps.json in the working folder, lower-case hex; empty when there is none. */
export function fingerprint(work: string): string {
  const file = path.join(work, 'steps.json');
  return fs.existsSync(file) ? createHash('sha256').update(fs.readFileSync(file)).digest('hex') : '';
}

/** How long each step's narration is (voice.json), or undefined before anything was said. */
export function readNarration(work: string, language: string | undefined): Map<number, number> | undefined {
  const file = path.join(work, 'voice.json');
  return fs.existsSync(file) ? narrationFrom(fs.readFileSync(file, 'utf8'), language) : undefined;
}

/** How long each action took when this very story was measured (actions.json), or undefined. */
export function readActions(work: string): Map<number, number> | undefined {
  const file = path.join(work, 'actions.json');
  return fs.existsSync(file) ? actionsFrom(fs.readFileSync(file, 'utf8'), fingerprint(work)) : undefined;
}

/**
 * Adds a story to stories.json. Several workers may list at once, so the file is read and written
 * under a lock file; an entry of the same slug is replaced.
 */
export async function addStory(out: string, entry: Record<string, JsonValue>): Promise<void> {
  fs.mkdirSync(out, { recursive: true });
  const file = path.join(out, 'stories.json');
  const lock = file + '.lock';
  const deadline = Date.now() + 30_000;

  for (;;) {
    try {
      fs.closeSync(fs.openSync(lock, 'wx'));
      break;
    } catch (error) {
      if ((error as NodeJS.ErrnoException).code !== 'EEXIST') throw error;
      if (Date.now() > deadline) throw new Error(`cueline: ${lock} has been held for 30 seconds; delete it if no test is running.`);
      await delay(25);
    }
  }

  try {
    const entries: Record<string, JsonValue>[] = fs.existsSync(file)
      ? (JSON.parse(fs.readFileSync(file, 'utf8')).stories as Record<string, JsonValue>[])
      : [];
    const others = entries.filter(e => e.slug !== entry.slug);
    writeText(out, 'stories.json', storiesJson([...others, entry]));
  } finally {
    fs.rmSync(lock, { force: true });
  }
}

/** A browser script the .NET SDK injects (cursor, light, clapperboard, filming notice, covers), read from beside this package. */
export function browserScript(name: 'cursor.js' | 'look.js' | 'slate.js' | 'filming.js' | 'redact.js'): string {
  return fs.readFileSync(path.join(__dirname, '..', 'browser', name), 'utf8');
}

/** The size of a PNG, from its header. */
export function pngSize(png: Uint8Array): { width: number; height: number } {
  const view = new DataView(png.buffer, png.byteOffset, png.byteLength);
  return { width: view.getUint32(16), height: view.getUint32(20) };
}
