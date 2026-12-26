import { toJson, type JsonValue } from './json';
import { CONTRACT_VERSION } from './story';
import type { Box } from './step';

/** One numbered step's span, on the session's clock. */
export interface PlayedStep {
  n: number;
  startMs: number;
  actionEndMs: number;
  endMs: number;
  marks: Box[];
  inset?: { width: number; height: number; highlight?: Box; density?: number };
  still?: { file: string; control?: string };
}

/** A span of off-camera work, on the session's clock. */
export interface Cut {
  fromMs: number;
  toMs: number;
}

/** One take: one video file, on the session's clock. */
export interface Take {
  n: number;
  /** The video's file name in record/, or undefined when nothing was recorded. */
  video: string | undefined;
  startedAtMs: number;
  closedAtMs: number;
  slateEndedAtMs: number | undefined;
}

/** How a run moves: at a viewer's pace on camera, as fast as the application bears otherwise. */
export interface Tempo {
  typingDelayMs: number;
  cursorTravelMs: number;
  pauseAfterStepMs: number;
  scrollMs: number;
}

/** The .NET SDK's `Tempo.Human`. */
export const HUMAN: Tempo = { typingDelayMs: 37, cursorTravelMs: 400, pauseAfterStepMs: 300, scrollMs: 450 };

/** The .NET SDK's `Tempo.Fast`: plain test runs and off-camera work. */
export const FAST: Tempo = { typingDelayMs: 15, cursorTravelMs: 0, pauseAfterStepMs: 0, scrollMs: 0 };

/** A frames-only run: drawn like a film, hurried through everything a still does not show. */
export const FRAMES: Tempo = { ...FAST, cursorTravelMs: 1 };

/** How long the clapperboard stays up by default, for the recorder to have started. */
export const SLATE_HOLD_MS = 4000;

/** A breath after the card comes down, read before it. */
export const SLATE_SETTLE_MS = 300;

/** The clapperboard's colour: a full-viewport card no interface contains. */
export const SLATE_COLOUR = '#ff00ff';

/** A frames-only run waits this long after the hold before its picture. */
export const STILL_SETTLE_MS = 300;

/** `timeline.json`: every take, its steps and cuts rebased onto the take's own clock. */
export function timelineJson(steps: readonly PlayedStep[], cuts: readonly Cut[], takes: readonly Take[]): string {
  const described = takes.map(take => {
    const inTake = steps.filter(s => s.startMs >= take.startedAtMs && s.startMs < take.closedAtMs);

    const takeCuts: JsonValue[] = [];
    for (const cut of cuts) {
      const from = Math.max(cut.fromMs, take.startedAtMs);
      const to = Math.min(cut.toMs, take.closedAtMs);
      if (to > from) takeCuts.push({ fromMs: from - take.startedAtMs, toMs: to - take.startedAtMs });
    }

    return {
      n: take.n,
      video: take.video,
      closedAtMs: take.closedAtMs - take.startedAtMs,
      steps: inTake.map(s => ({
        n: s.n,
        startMs: s.startMs - take.startedAtMs,
        actionEndMs: s.actionEndMs - take.startedAtMs,
        endMs: s.endMs - take.startedAtMs,
        marks: s.marks.length === 0 ? undefined : s.marks.map(box),
        inset: s.inset
          ? {
              file: insetFileFor(s.n),
              width: s.inset.width,
              height: s.inset.height,
              highlight: s.inset.highlight ? box(s.inset.highlight) : undefined,
              density:
                s.inset.density === undefined || Math.abs(s.inset.density - 1) < 0.001
                  ? undefined
                  : Math.round(s.inset.density * 1000) / 1000,
            }
          : undefined,
      })),
      cuts: takeCuts,
      slateEndedAtMs: take.slateEndedAtMs === undefined ? undefined : take.slateEndedAtMs - take.startedAtMs,
    };
  });

  return toJson({ cueline: CONTRACT_VERSION, takes: described });
}

/** `actions.json`: how long each step's action took, keyed by step number. */
export function actionsJson(steps: readonly PlayedStep[], fingerprint: string): string {
  const measured: Record<string, number> = {};
  for (const step of steps) measured[String(step.n)] = step.actionEndMs - step.startMs;
  return toJson({ cueline: CONTRACT_VERSION, story: fingerprint, steps: measured });
}

/** `stills.json`: the pictures a frames-only run took. */
export function stillsJson(steps: readonly PlayedStep[]): string {
  return toJson({
    cueline: CONTRACT_VERSION,
    steps: steps.map(s => ({ n: s.n, file: s.still?.file, control: s.still?.control })),
  });
}

/** `redactions.json`: how many distinct places a filmed or frames-only run covered, for the render report. */
export function redactionsJson(
  places: number,
  unread: readonly { selector: string; from: string }[] = [],
  warnings: readonly string[] = [],
): string {
  return toJson({
    cueline: CONTRACT_VERSION,
    places,
    unread: unread.length > 0 ? unread.map(u => ({ selector: u.selector, from: u.from })) : undefined,
    warnings: warnings.length > 0 ? [...warnings] : undefined,
  });
}

/** `stories.json`, from its entries. */
export function storiesJson(entries: readonly Record<string, JsonValue>[]): string {
  return toJson({ cueline: CONTRACT_VERSION, stories: [...entries] });
}

/** Where a step's inset picture goes, beside timeline.json. */
export function insetFileFor(n: number): string {
  return `insets/step-${String(n).padStart(2, '0')}.png`;
}

/** The whole screen of a step, beside stills.json. */
export function stillFileFor(n: number): string {
  return `stills/step-${String(n).padStart(2, '0')}.png`;
}

/** The control a step touched, on its own. */
export function controlFileFor(n: number): string {
  return `stills/step-${String(n).padStart(2, '0')}-control.png`;
}

function box(b: Box): JsonValue {
  return { x: Math.round(b.x), y: Math.round(b.y), w: Math.max(0, Math.round(b.w)), h: Math.max(0, Math.round(b.h)) };
}

/**
 * The part of the screen the guide's picture of a control is cut from: everything the step touched,
 * with room round it — or none when that is nearly the whole screen. The .NET SDK's `ControlCrop`.
 */
export function controlCrop(marks: readonly Box[], width: number, height: number): Box | undefined {
  if (marks.length === 0 || width <= 0 || height <= 0) return undefined;

  const left = Math.min(...marks.map(m => m.x));
  const top = Math.min(...marks.map(m => m.y));
  const right = Math.max(...marks.map(m => m.x + m.w));
  const bottom = Math.max(...marks.map(m => m.y + m.h));
  const room = Math.max(24, Math.trunc(Math.max(right - left, bottom - top) * 0.25));
  const clamp = (v: number, max: number) => Math.min(Math.max(v, 0), max);

  const x = clamp(left - room, width);
  const y = clamp(top - room, height);
  const w = clamp(right + room, width) - x;
  const h = clamp(bottom + room, height) - y;

  if (w <= 0 || h <= 0 || (w >= width * 0.8 && h >= height * 0.8)) return undefined;

  return { x, y, w, h };
}
