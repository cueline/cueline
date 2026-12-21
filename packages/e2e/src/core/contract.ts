/**
 * The `CUELINE_*` variables `cueline render` sets for every run of a test (docs/contract): which run
 * this is, which story, which language, and where to write.
 */
import type { ProjectSettings } from './project';
import { FAST, FRAMES, HUMAN, type Tempo } from './timeline';

/** What this run of the test is asked to do. `plain` is an ordinary test run: nothing recorded, nothing drawn. */
export type RunKind = 'plain' | 'describe' | 'list' | 'measure' | 'record' | 'frames';

/** Every variable a test reads, by name. */
export const VARIABLES = [
  'CUELINE_DESCRIBE',
  'CUELINE_LIST',
  'CUELINE_MEASURE',
  'CUELINE_RECORD',
  'CUELINE_FRAMES',
  'CUELINE_STORY',
  'CUELINE_LANG',
  'CUELINE_WORK',
  'CUELINE_OUT',
  'CUELINE_PROJECT',
] as const;

/** What the run was told. */
export interface RunEnvironment {
  kind: RunKind;
  /** The slug of the story to play; absent on a listing run and on a plain one. */
  story: string | undefined;
  /** The language being filmed, for a story filmed per language. */
  language: string | undefined;
  /** The story's working folder (steps.json, voice.json, actions.json). */
  work: string | undefined;
  /** This run's own folder (timeline.json, record/, stills/, stories.json). */
  out: string | undefined;
  /** The folder cueline.json is in. */
  project: string | undefined;
}

/** A flag counts as set when its value is anything but empty, `0` or `false`. */
export function isSet(value: string | undefined): boolean {
  if (value === undefined || value === null) return false;
  const text = String(value).trim();
  return text.length > 0 && text !== '0' && text.toLowerCase() !== 'false';
}

/** Reads the run from a lookup — `process.env` in Node, `Cypress.env()` in the browser. */
export function readEnvironment(lookup: (name: string) => string | undefined): RunEnvironment {
  const value = (name: string) => {
    const found = lookup(name);
    return found === undefined || found === null || String(found).length === 0 ? undefined : String(found);
  };

  const flags: [string, RunKind][] = [
    ['CUELINE_DESCRIBE', 'describe'],
    ['CUELINE_LIST', 'list'],
    ['CUELINE_MEASURE', 'measure'],
    ['CUELINE_RECORD', 'record'],
    ['CUELINE_FRAMES', 'frames'],
  ];

  const set = flags.filter(([name]) => isSet(value(name))).map(([, kind]) => kind);

  if (set.length > 1)
    throw new Error(`cueline: exactly one kind of run is set at a time, and this one is told ${set.join(' and ')}.`);

  const kind = set[0] ?? 'plain';
  const environment: RunEnvironment = {
    kind,
    story: value('CUELINE_STORY'),
    language: value('CUELINE_LANG'),
    work: value('CUELINE_WORK'),
    out: value('CUELINE_OUT'),
    project: value('CUELINE_PROJECT'),
  };

  if (kind !== 'plain' && environment.out === undefined)
    throw new Error(`cueline: this run is told to ${kind}, but not where to write: CUELINE_OUT is not set.`);
  if ((kind === 'describe' || kind === 'measure') && environment.work === undefined)
    throw new Error(`cueline: this run is told to ${kind}, but CUELINE_WORK is not set.`);

  return environment;
}

/** Whether a story is the one this run plays: every story on a listing or plain run, the named one otherwise. */
export function plays(environment: RunEnvironment, slug: string): boolean {
  if (environment.kind === 'list' || environment.story === undefined) return true;
  return environment.story === slug;
}

/** How a kind of run plays, the same in every runner. */
export interface RunMode {
  /** Whether anybody will watch this run (a film, a measurement, the guide's pictures): the cursor and the light are drawn. */
  audience: boolean;
  /** Whether this run is filmed. */
  filming: boolean;
  /** At a viewer's pace when filmed or measured, hurried for the guide's pictures, at test speed otherwise. */
  tempo: Tempo;
}

/** How a kind of run plays. */
export function runMode(kind: RunKind): RunMode {
  return {
    audience: kind === 'record' || kind === 'measure' || kind === 'frames',
    filming: kind === 'record',
    tempo: kind === 'record' || kind === 'measure' ? HUMAN : kind === 'frames' ? FRAMES : FAST,
  };
}

/** The language being filmed: CUELINE_LANG, else the project's first language, else `en`. */
export function runLanguage(environment: RunEnvironment, settings: ProjectSettings): string {
  return environment.language ?? settings.languages[0] ?? 'en';
}
