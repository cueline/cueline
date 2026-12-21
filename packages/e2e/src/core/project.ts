/**
 * What a test reads from the files `cueline` leaves for it: `cueline.json` (the picture's size, the
 * address, the look), `voice.json` (how long each sentence is) and `actions.json` (how long each
 * action took last time). Pure text in, values out, so the browser side of Cypress can use it too.
 */
import { stripJsonc } from './jsonc';
import { canonicalLanguage } from './language';
import { isObject, layer, parseConfig, property, type ConfigScope, type JsonObject } from './layers';
import { checkRedactPattern } from './redaction';

export { stripJsonc };

/** What a run takes from cueline.json. */
export interface ProjectSettings {
  languages: string[];
  /** The page's size as it is recorded: the film's size over the zoom. */
  width: number;
  height: number;
  url: string | undefined;
  /** `look.highlight`: dim (the default), outline or none. */
  highlight: 'dim' | 'outline' | 'none';
  /** `look.scroll`: when-needed (the default) or center. */
  scroll: 'when-needed' | 'center';
  /**
   * `look.timing`: where a step's action falls in its sentence once a render has measured both —
   * auto (the default: a click or typing lands as its sentence ends, any other step shows as its
   * sentence starts), show-first or act-last.
   */
  timing: ActionTiming;
  /** `look.outline`: the frame the outline highlight draws. */
  outline: OutlineLook;
  /**
   * `look.redact`: how covered data looks and what every film covers — or undefined when the project
   * says nothing and declares no brand colour a cover could take. A story's own `.redact(...)` is then
   * covered in {@link DEFAULT_REDACT}.
   */
  redact: RedactLook | undefined;
}

/** How covered data looks, and what a project covers in every film — the .NET SDK's `RedactLook`, for a browser. */
export interface RedactLook {
  /** `box` — a solid block — or `blur`, which keeps the shape and loses the content. */
  style: 'box' | 'blur';
  /** The block's colour, or the tint over the blur: `#rrggbb`. */
  color: string;
  /** CSS selectors covered in every film. */
  selectors: string[];
  /** Text patterns covered in every film: preset names or regular expressions. */
  patterns: string[];
}

/** What a story's own `.redact(...)` looks like when the project says nothing. */
export const DEFAULT_REDACT: RedactLook = { style: 'box', color: '#111111', selectors: [], patterns: [] };

/** The frame the outline highlight draws round a step's target, as look.js reads it. */
export interface OutlineLook {
  /** `#rrggbb`. */
  color: string;
  widthPx: number;
  holdMs: number;
  fadeMs: number;
}

/** The frame Cueline has always drawn: what a project that says nothing in `look.outline` gets. */
export const DEFAULT_OUTLINE: OutlineLook = { color: '#ff3b30', widthPx: 3, holdMs: 1100, fadeMs: 380 };

/** Where a step's action falls in its sentence: `look.timing`, or a step's actFirst() / actLast(). */
export type ActionTiming = 'auto' | 'show-first' | 'act-last';

/** `languages`, as the .NET SDK reads it: each in its canonical form and once; a code that is not one stops the run. */
function languagesFrom(languages: unknown[]): string[] {
  const read: string[] = [];
  for (const language of languages) {
    const canonical = canonicalLanguage(language);
    if (canonical === undefined)
      throw new Error(`"languages" in cueline.json lists '${String(language)}', which is not a language code. Write it as "en", "pl" or "en-GB".`);
    if (!read.includes(canonical)) read.push(canonical);
  }
  return read;
}

/** `look.timing`, as the .NET SDK's ActionTimings.Parse reads it: a name it does not know stops the run. */
export function timingFrom(value: unknown): ActionTiming {
  if (value === undefined || value === null || (typeof value === 'string' && !value.trim())) return 'auto';
  const name = String(value).trim().toLowerCase();
  if (name === 'auto' || name === 'show-first' || name === 'act-last') return name;
  throw new Error(`cueline.json: "look.timing" is "${String(value)}"; it can be "auto", "show-first" or "act-last".`);
}

export const DEFAULT_SETTINGS: ProjectSettings = {
  languages: [],
  width: 1920,
  height: 1080,
  url: undefined,
  highlight: 'dim',
  scroll: 'when-needed',
  timing: 'auto',
  outline: DEFAULT_OUTLINE,
  redact: undefined,
};

/**
 * Reads cueline.json, comments and trailing commas allowed (it is JSONC), as one story is recorded
 * with it: the story's line — or the default line, for a story that names none — then its own
 * settings, laid over the file (see layers.ts). Keys are read without regard to case, as the .NET SDK
 * reads them.
 */
export function parseProject(text: string, scope: ConfigScope = {}): ProjectSettings {
  return settingsFrom(configFor(parseConfig(text), scope));
}

/** The file with a story's line and settings laid over it; the file itself when there is nothing to lay. */
export function configFor(file: JsonObject, scope: ConfigScope): JsonObject {
  return layer(file, scope) ?? file;
}

/** What a run takes from cueline.json, already laid. */
export function settingsFrom(config: JsonObject): ProjectSettings {
  const capture = objectAt(config, 'capture');
  const look = objectAt(config, 'look');
  const zoomValue = valueAt(capture, 'zoom');
  const widthValue = valueAt(capture, 'width');
  const heightValue = valueAt(capture, 'height');
  const zoom = typeof zoomValue === 'number' ? zoomValue : 1;
  const width = typeof widthValue === 'number' ? widthValue : 1920;
  const height = typeof heightValue === 'number' ? heightValue : 1080;
  const highlight = String(valueAt(look, 'highlight') ?? 'dim').toLowerCase();
  const languages = valueAt(config, 'languages');
  const url = valueAt(config, 'url');

  return {
    languages: Array.isArray(languages) ? languagesFrom(languages) : [],
    width: recorded(width, zoom),
    height: recorded(height, zoom),
    url: typeof url === 'string' && url.trim() ? url.trim() : undefined,
    highlight: highlight === 'outline' || highlight === 'none' ? highlight : 'dim',
    scroll: String(valueAt(look, 'scroll') ?? '').toLowerCase() === 'center' ? 'center' : 'when-needed',
    timing: timingFrom(valueAt(look, 'timing')),
    outline: outlineFrom(objectAt(look, 'outline'), valueAt(objectAt(objectAt(config, 'brand'), 'colors'), 'accent')),
    redact: redactFrom(valueAt(look, 'redact'), objectAt(objectAt(config, 'brand'), 'colors')),
  };
}

/**
 * `look.redact`, checked, as the .NET SDK's RedactLook.From reads it: the colour falls back to the
 * darker of the brand's declared background and text, then to #111111. Undefined when the project
 * asked for nothing and declares no colour a cover could take. An unknown style, a colour that is
 * not one or a pattern that does not compile stops the run, naming the key.
 */
export function redactFrom(redact: unknown, brandColors: JsonObject = {}): RedactLook | undefined {
  const branded = coverColor(brandColors);

  if (!isObject(redact)) return branded ? { ...DEFAULT_REDACT, color: branded } : undefined;

  const givenStyle = valueAt(redact, 'style');
  const style = String(givenStyle ?? 'box').trim().toLowerCase();

  if (style !== 'box' && style !== 'blur')
    throw new Error(`cueline.json: "look.redact.style" is "${String(givenStyle)}"; it can be "box" or "blur".`);

  const patterns = valueAt(redact, 'patterns');
  for (const pattern of Array.isArray(patterns) ? patterns : []) checkRedactPattern(pattern, '"look.redact.patterns" in cueline.json');

  const color = property(redact, 'color');
  const written = color ? (color[1] ?? DEFAULT_REDACT.color) : (branded ?? DEFAULT_REDACT.color);

  return {
    style: style as RedactLook['style'],
    color: hexColor(written, 'look.redact.color'),
    selectors: clean(valueAt(redact, 'selectors')),
    patterns: clean(patterns),
  };
}

/** The darker of the brand's declared background and text, so a cover still reads as one — the .NET SDK's BrandMarks.Cover. */
function coverColor(colors: JsonObject): string | undefined {
  const declared = (['background', 'text'] as const)
    .map(role => [role, valueAt(colors, role)] as const)
    .filter(([, value]) => value !== undefined && value !== null)
    .map(([role, value]) => brandColor(value, role));

  let darkest: string | undefined;
  for (const color of declared) if (!darkest || luminance(color) < luminance(darkest)) darkest = color;
  return darkest;
}

function brandColor(value: unknown, role: string): string {
  const text = String(value).trim();
  if (!text.startsWith('#')) throw new Error(`cueline.json: "brand.colors.${role}" is "${String(value)}"; write it as #rrggbb or #rgb.`);
  try {
    return hexColor(text, `brand.colors.${role}`);
  } catch {
    throw new Error(`cueline.json: "brand.colors.${role}" is "${String(value)}"; write it as #rrggbb or #rgb.`);
  }
}

function luminance(hex: string): number {
  const channel = (at: number) => parseInt(hex.slice(at, at + 2), 16);
  return 0.299 * channel(1) + 0.587 * channel(3) + 0.114 * channel(5);
}

/** Trimmed, without blanks and repeats, in the order written. */
function clean(values: unknown): string[] {
  if (!Array.isArray(values)) return [];
  const kept: string[] = [];
  for (const value of values) {
    if (typeof value !== 'string' || value.trim().length === 0) continue;
    if (!kept.includes(value.trim())) kept.push(value.trim());
  }
  return kept;
}

/**
 * `look.outline` over the defaults, as the .NET SDK's OutlineLook reads it: every field optional; the
 * colour falls back to the brand's accent when one is declared, then to red. A colour that is not one
 * or a number out of range stops the run, naming the key.
 */
export function outlineFrom(outline: JsonObject, accent?: unknown): OutlineLook {
  const given = valueAt(outline, 'color');
  const color =
    given !== undefined && given !== null
      ? hexColor(given, 'look.outline.color')
      : typeof accent === 'string' && /^#?([0-9a-f]{3}|[0-9a-f]{6})$/i.test(accent.trim())
        ? hexColor(accent, 'brand.colors.accent')
        : DEFAULT_OUTLINE.color;

  return {
    color,
    widthPx: checked(outline, 'widthPx', DEFAULT_OUTLINE.widthPx, 1, 40),
    holdMs: checked(outline, 'holdMs', DEFAULT_OUTLINE.holdMs, 0, 60000),
    fadeMs: checked(outline, 'fadeMs', DEFAULT_OUTLINE.fadeMs, 0, 60000),
  };
}

function hexColor(value: unknown, key: string): string {
  const hex = String(value).trim().replace(/^#/, '');
  const full = hex.length === 3 ? hex.split('').map(c => c + c).join('') : hex;

  if (!/^[0-9a-f]{6}$/i.test(full))
    throw new Error(`cueline.json: "${key}" is "${String(value)}"; write it as #rrggbb or #rgb.`);

  return '#' + full.toLowerCase();
}

function checked(node: JsonObject, name: string, fallback: number, min: number, max: number): number {
  const value = valueAt(node, name);

  if (value === undefined || value === null) return fallback;

  if (typeof value !== 'number' || !Number.isInteger(value) || value < min || value > max)
    throw new Error(`cueline.json: "look.outline.${name}" is ${JSON.stringify(value)}; it has to be between ${min} and ${max}.`);

  return value;
}

function valueAt(node: JsonObject, name: string): unknown {
  return property(node, name)?.[1];
}

function objectAt(node: JsonObject, name: string): JsonObject {
  const found = valueAt(node, name);
  return isObject(found) ? found : {};
}

/** The .NET SDK's rule: the film's size over the zoom, to an even number (banker's rounding). */
function recorded(size: number, zoom: number): number {
  return zoom > 0 ? roundHalfEven(size / zoom / 2) * 2 : size;
}

function roundHalfEven(value: number): number {
  const floor = Math.floor(value);
  const diff = value - floor;
  if (diff > 0.5) return floor + 1;
  if (diff < 0.5) return floor;
  return floor % 2 === 0 ? floor : floor + 1;
}


/**
 * How long each step's narration is, from voice.json: the language's own steps for a story filmed
 * per language, the longest of every language otherwise. Undefined when there is nothing.
 */
export function narrationFrom(text: string, language: string | undefined): Map<number, number> | undefined {
  const voice = JSON.parse(text) as {
    languages?: Record<string, { steps?: { n: number; ms: number }[] }>;
    longestPerStep?: Record<string, number>;
  };

  // Keys compared in canonical form: a voice.json left by an older run may write `en-gb` for `en-GB`.
  const wanted = language === undefined ? undefined : canonicalLanguage(language) ?? language;
  const own = wanted === undefined
    ? undefined
    : Object.entries(voice.languages ?? {}).find(([key]) => (canonicalLanguage(key) ?? key) === wanted)?.[1];
  if (own) {
    return new Map((own.steps ?? []).map(s => [s.n, s.ms] as [number, number]));
  }

  const durations = new Map<number, number>();
  for (const [step, ms] of Object.entries(voice.longestPerStep ?? {})) {
    const n = Number(step);
    if (Number.isInteger(n)) durations.set(n, ms);
  }
  return durations.size > 0 ? durations : undefined;
}

/** How long each action took when it was measured, when the measurement is of this story. */
export function actionsFrom(text: string, fingerprint: string): Map<number, number> | undefined {
  const actions = JSON.parse(text) as { story?: string; steps?: Record<string, number> };

  if (actions.story !== fingerprint) return undefined;

  const measured = new Map<number, number>();
  for (const [step, ms] of Object.entries(actions.steps ?? {})) {
    const n = Number(step);
    if (Number.isInteger(n)) measured.set(n, ms);
  }
  return measured.size > 0 ? measured : undefined;
}
