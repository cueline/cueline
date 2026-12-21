/**
 * cueline.json as one story is recorded with it: the file, then the line the story belongs to, then
 * the story's own settings. The .NET SDK's `ConfigLayers`, ported rule for rule, so a TypeScript story
 * and the command line that cuts its film read the same settings:
 *
 * - objects are merged key by key, all the way down;
 * - a list or a value replaces what was there;
 * - an explicit `null` switches what was there off;
 * - keys are compared without regard to case, as the file is read;
 * - a setting is a dotted key (`look.watermark.opacity`) and a value as text, read the way the key is.
 *
 * No variant: a variant is cut from a recording that already exists, so a recording never sees one.
 */
import { CONFIG_KEYS, type ConfigKind, type ConfigReach, type ConfigShape } from './config-keys';
import { stripJsonc } from './jsonc';

/** A JSON object, as cueline.json is parsed. */
export type JsonObject = { [key: string]: unknown };

/** One key of cueline.json. */
export interface ConfigKey {
  path: string;
  kind: ConfigKind;
  shape: ConfigShape;
  reach: ConfigReach;
}

/** What is laid over the file for one story: its line, and its settings — dotted key to value as text. */
export interface ConfigScope {
  line?: string;
  settings?: Readonly<Record<string, string | null>>;
}

/** The key that marks a project's default line, inside `lines`. */
export const DEFAULT_LINE_KEY = 'default';

const KEYS: readonly ConfigKey[] = CONFIG_KEYS.map(([path, kind, shape, reach]) => ({ path, kind, shape, reach }));

/** A setting may differ per story when it and everything below it is a setting of one film. */
const perStory = (key: ConfigKey) => key.reach === 'film';

/** A line may change everything but what is one for the whole project. */
const perLine = (key: ConfigKey) => key.reach !== 'project';

/** Parses cueline.json — comments and trailing commas allowed — and requires an object. */
export function parseConfig(text: string, what = 'cueline.json'): JsonObject {
  let parsed: unknown;

  try {
    parsed = JSON.parse(stripJsonc(text));
  } catch (error) {
    throw new Error(`cueline: ${what} is not valid JSON: ${(error as Error).message}`);
  }

  if (!isObject(parsed)) throw new Error(`cueline: ${what} is not a JSON object.`);
  return parsed;
}

/** Whether a value is a JSON object (not a list, not null). */
export function isObject(value: unknown): value is JsonObject {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

/** The property of an object named so, compared without regard to case, or undefined. */
export function property(node: JsonObject, name: string): [string, unknown] | undefined {
  const lower = name.toLowerCase();
  for (const key of Object.keys(node)) if (key.toLowerCase() === lower) return [key, node[key]];
  return undefined;
}

/**
 * Lays `overlay` over `target`, in place: objects merged key by key, anything else — a list, a value,
 * `null` — replacing what was there, under the key the target already had.
 */
export function merge(target: JsonObject, overlay: JsonObject | undefined): JsonObject {
  if (overlay === undefined) return target;

  for (const [name, value] of Object.entries(overlay)) {
    const existing = property(target, name);

    if (isObject(value) && existing && isObject(existing[1])) {
      merge(existing[1], value);
      continue;
    }

    if (existing) delete target[existing[0]];
    target[existing?.[0] ?? name] = copy(value);
  }

  return target;
}

/** Sets one dotted key, making the objects on the way to it; keys are found without regard to case. */
export function setKey(target: JsonObject, key: string, value: unknown): void {
  const parts = key.split('.');
  let at = target;

  for (const part of parts.slice(0, -1)) {
    const found = property(at, part);

    if (found && isObject(found[1])) {
      at = found[1];
      continue;
    }

    const made: JsonObject = {};
    if (found) delete at[found[0]];
    at[part] = made;
    at = made;
  }

  const last = parts[parts.length - 1];
  const existing = property(at, last);
  if (existing) delete at[existing[0]];
  at[existing?.[0] ?? last] = value;
}

/**
 * The key a dotted path names — `voices.pl.voice` is `voices.*.voice` — without regard to case, or
 * undefined when it names none.
 */
export function findKey(dotted: string): ConfigKey | undefined {
  const parts = dotted.split('.');
  let best: ConfigKey | undefined;
  let bestLiteral = -1;

  for (const key of KEYS) {
    const pattern = key.path.split('.');
    if (pattern.length !== parts.length) continue;

    let literal = 0;
    let matches = true;

    for (let i = 0; i < parts.length && matches; i++) {
      if (pattern[i] === '*') matches = parts[i].length > 0;
      else if (pattern[i].toLowerCase() === parts[i].toLowerCase()) literal++;
      else matches = false;
    }

    if (matches && literal > bestLiteral) {
      best = key;
      bestLiteral = literal;
    }
  }

  return best;
}

/** Every key below one: a section's settings, a map's entries. */
function below(key: ConfigKey): ConfigKey[] {
  return KEYS.filter(k => k.path.startsWith(key.path + '.'));
}

/** Whether a rule holds for a key and every key below it. */
function holds(key: ConfigKey, allowed: (key: ConfigKey) => boolean): boolean {
  return allowed(key) && below(key).every(allowed);
}

/**
 * What a setting sets, as JSON: the value read the way the key is — a number, `true` or `false`, an
 * object or a list written as JSON, anything else as the text itself. `null` switches it off.
 */
export function parseSetting(key: string, value: string | null): unknown {
  const found = findKey(key);

  if (!found)
    throw new Error(`cueline: setting "${key}" is not a setting of cueline.json.${didYouMean(suggest(key))}`);

  if (!holds(found, perStory))
    throw new Error(
      `cueline: setting "${key}" is ${reachWords(found)}, so one story cannot set it. Set it in cueline.json` +
        (perLine(found) ? ', or in the story\'s line.' : '.'),
    );

  if (value === null) return null;

  switch (found.kind) {
    case 'string':
      return value;

    case 'bool': {
      const flag = value.trim().toLowerCase();
      if (flag === 'true' || flag === 'false') return flag === 'true';
      throw new Error(`cueline: setting "${key}" = "${value}": "${key}" is true or false.`);
    }

    case 'number':
      if (/^\s*[+-]?(\d+\.?\d*|\.\d+)([eE][+-]?\d+)?\s*$/.test(value)) return Number(value.trim());
      throw new Error(`cueline: setting "${key}" = "${value}": "${key}" is a number, written with a dot: "0.5".`);

    default:
      try {
        return JSON.parse(stripJsonc(value));
      } catch (error) {
        throw new Error(
          `cueline: setting "${key}" takes JSON — an object or a list, as cueline.json would write it — and "${value}" is not: ${(error as Error).message}`,
        );
      }
  }
}

/** A section of named objects — `lines`, `variants` — by name; empty when the file has none. */
export function section(file: JsonObject, name: string): Record<string, JsonObject> {
  const found = property(file, name)?.[1];
  const entries: Record<string, JsonObject> = {};

  if (found === undefined || found === null) return entries;

  if (!isObject(found)) throw new Error(`cueline: "${name}" in cueline.json is an object: a name, then the settings that differ.`);

  for (const [entry, value] of Object.entries(found)) {
    if (!isObject(value))
      throw new Error(`cueline: "${name}.${entry}" in cueline.json is an object: the settings that differ, as cueline.json writes them.`);
    entries[entry] = value;
  }

  return entries;
}

/** Whether a line is marked `"default": true`. */
export function isDefaultLine(line: JsonObject): boolean {
  return property(line, DEFAULT_LINE_KEY)?.[1] === true;
}

/** The line marked `"default": true`, or undefined when none is; more than one is an error. */
export function defaultLine(lines: Record<string, JsonObject>): string | undefined {
  const marked = Object.keys(lines)
    .filter(name => isDefaultLine(lines[name]))
    .sort(ordinal);

  if (marked.length > 1)
    throw new Error(
      `cueline: Lines ${marked.map(m => `"${m}"`).join(' and ')} are all marked "default": true in cueline.json. A story that names no line goes into one of them; mark only that one.`,
    );

  return marked[0];
}

/** The line a story is in: the one it names, else the default line, else none. A line that does not exist is an error. */
export function resolveLine(lines: Record<string, JsonObject>, line: string | undefined): string | undefined {
  if (line === undefined || line.trim().length === 0) return defaultLine(lines);
  if (Object.prototype.hasOwnProperty.call(lines, line)) return line;
  throw new Error(`cueline: ${unknown('line', line, Object.keys(lines), 'lines')}`);
}

/** What is wrong with one line: a key that is not a setting, or one that is the same for the whole project. */
export function checkLine(name: string, line: JsonObject): string[] {
  const problems: string[] = [];
  const marker = property(line, DEFAULT_LINE_KEY);

  if (marker && typeof marker[1] !== 'boolean')
    problems.push(`"lines.${name}.${marker[0]}" in cueline.json is true or false: whether a story that names no line is in this one.`);

  check(
    line,
    undefined,
    perLine,
    problems,
    (path, key) =>
      `"${path}" in line "${name}" of cueline.json is ${reachWords(key)}, so it cannot differ between lines. Set it once, outside "lines".`,
    path => `"${path}" in line "${name}" of cueline.json is not a setting.`,
    DEFAULT_LINE_KEY,
  );

  return problems;
}

/**
 * The file with the story's line and settings laid over it, or undefined when there was nothing to
 * lay — no line, no setting — so the file reads exactly as it always has. The file is not changed.
 */
export function layer(file: JsonObject, scope: ConfigScope): JsonObject | undefined {
  const layered = copy(file) as JsonObject;
  let laid = false;

  const lines = section(file, 'lines');
  const line = resolveLine(lines, scope.line);

  if (line !== undefined) {
    const problems = checkLine(line, lines[line]);
    if (problems.length > 0) throw new Error(`cueline: ${problems.join('\n')}`);

    const overlay = copy(lines[line]) as JsonObject;
    const marker = property(overlay, DEFAULT_LINE_KEY);
    if (marker) delete overlay[marker[0]];

    merge(layered, overlay);
    laid = true;
  }

  // In the order of the keys, as the .NET SDK holds them.
  for (const key of Object.keys(scope.settings ?? {}).sort(ordinal)) {
    setKey(layered, key, parseSetting(key, scope.settings![key]));
    laid = true;
  }

  return laid ? layered : undefined;
}

function check(
  partial: JsonObject,
  prefix: string | undefined,
  allowed: (key: ConfigKey) => boolean,
  problems: string[],
  refused: (path: string, key: ConfigKey) => string,
  unknownKey: (path: string) => string,
  skip: string | undefined,
): void {
  for (const [name, value] of Object.entries(partial)) {
    if (prefix === undefined && (name === '$schema' || (skip !== undefined && name.toLowerCase() === skip.toLowerCase()))) continue;

    const path = prefix === undefined ? name : `${prefix}.${name}`;
    const key = findKey(path);

    if (!key) {
      problems.push(unknownKey(path) + didYouMean(suggest(path)));
      continue;
    }

    if (isObject(value) && (key.shape === 'section' || key.shape === 'map') && (allowed(key) || below(key).some(allowed))) {
      check(value, path, allowed, problems, refused, unknownKey, undefined);
      continue;
    }

    if (!holds(key, allowed)) problems.push(refused(path, key));
  }
}

function reachWords(key: ConfigKey): string {
  return key.reach === 'project'
    ? 'one setting for the whole project'
    : key.reach === 'line'
      ? 'the same for every story of a line'
      : 'a setting of one film';
}

function unknown(what: string, name: string, known: string[], sectionName: string): string {
  const names = [...known].sort(ordinal);
  return names.length === 0
    ? `No ${what} is called "${name}": cueline.json has no "${sectionName}".`
    : `No ${what} is called "${name}" in "${sectionName}" of cueline.json.${didYouMean(closest(name, names))} It has: ${names.join(', ')}.`;
}

/** The key a misspelt path most likely meant, or undefined when none is close. */
export function suggest(dotted: string): string | undefined {
  const parts = dotted.split('.');
  return closest(
    dotted,
    KEYS.map(k =>
      k.path
        .split('.')
        .map((p, i) => (p === '*' && i < parts.length ? parts[i] : p))
        .join('.'),
    ),
  );
}

function closest(name: string, candidates: readonly string[]): string | undefined {
  const limit = Math.max(1, Math.min(3, Math.floor(name.length / 3)));
  let best: string | undefined;
  let bestDistance = Number.MAX_SAFE_INTEGER;

  for (const candidate of new Set(candidates)) {
    const distance = levenshtein(name.toLowerCase(), candidate.toLowerCase());
    if (distance <= limit && distance < bestDistance) {
      best = candidate;
      bestDistance = distance;
    }
  }

  return best;
}

function didYouMean(suggestion: string | undefined): string {
  return suggestion === undefined ? '' : ` Did you mean "${suggestion}"?`;
}

function levenshtein(a: string, b: string): number {
  let previous = Array.from({ length: b.length + 1 }, (_, j) => j);
  let current = new Array<number>(b.length + 1).fill(0);

  for (let i = 1; i <= a.length; i++) {
    current[0] = i;
    for (let j = 1; j <= b.length; j++) {
      const cost = a[i - 1] === b[j - 1] ? 0 : 1;
      current[j] = Math.min(current[j - 1] + 1, previous[j] + 1, previous[j - 1] + cost);
    }
    [previous, current] = [current, previous];
  }

  return previous[b.length];
}

/** Ordinal, as the .NET SDK sorts: by UTF-16 code unit. */
function ordinal(a: string, b: string): number {
  return a < b ? -1 : a > b ? 1 : 0;
}

function copy(value: unknown): unknown {
  return value === undefined ? undefined : JSON.parse(JSON.stringify(value));
}
