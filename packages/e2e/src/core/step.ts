/**
 * One position in a story: an action together with everything said over it, in every language. The
 * same concept, the same rules and the same error messages as the .NET SDK's `Step`, because the
 * same story has to read into the same `steps.json`, byte for byte.
 *
 * Step numbers come from list positions: off-camera work takes none. Narration must be readable with
 * no browser, so everything that touches the page belongs inside the action and nowhere else.
 */

import { canonicalLanguage } from './language';
import { Redaction } from './redaction';

/** What a position in a story is. */
export type StepKind = 'action' | 'still' | 'offCamera' | 'clip';

/** The work a step does. Playwright: an async function. Cypress: a function that queues `cy` commands. */
export type Action = () => unknown;

/** Where an inset goes. */
export type InsetPosition = 'top-right' | 'top-left' | 'bottom-right' | 'bottom-left' | 'left' | 'right';

/** A box, in the picture's own pixels. */
export interface Box {
  x: number;
  y: number;
  w: number;
  h: number;
}

/** A picture an inset took during the run. */
export interface InsetPicture {
  /** The PNG itself. */
  png: Uint8Array;
  /** Its width, in its own pixels. */
  width: number;
  /** Its height, in its own pixels. */
  height: number;
  /** A box to draw on it, in its own pixels. */
  highlight?: Box;
  /** How many of its pixels make one pixel of the page; 1 when left out. */
  density?: number;
}

const VIDEO_EXTENSIONS = ['.mp4', '.webm', '.mov', '.mkv', '.gif', '.m4v', '.avi'];

/** What an inset shows: a file, or a picture taken during the run. */
export class InsetSource {
  private constructor(
    readonly kind: 'image' | 'video' | 'capture',
    readonly file: string | undefined,
    readonly take: (() => Promise<InsetPicture>) | undefined,
  ) {}

  /** A still picture from a file: a bare name in the assets folder, `{assets}/…`, or an absolute path. */
  static image(file: string): InsetSource {
    return new InsetSource('image', named(file), undefined);
  }

  /** A short video from a file, looped for as long as the step lasts. */
  static video(file: string): InsetSource {
    return new InsetSource('video', named(file), undefined);
  }

  /** A file, read as a video or a still by its extension — what a plain string becomes. */
  static file(file: string): InsetSource {
    const name = named(file);
    const dot = name.lastIndexOf('.');
    const extension = dot >= 0 ? name.slice(dot).toLowerCase() : '';
    return VIDEO_EXTENSIONS.includes(extension) ? InsetSource.video(name) : InsetSource.image(name);
  }

  /** A picture taken during a filmed run, by a function that returns it. */
  static capture(take: () => Promise<InsetPicture>): InsetSource {
    if (typeof take !== 'function') throw new TypeError('cueline: a captured inset needs a function that takes the picture.');
    return new InsetSource('capture', undefined, take);
  }
}

function named(file: string): string {
  if (typeof file !== 'string' || file.trim().length === 0)
    throw new Error('cueline: an inset needs a file. Name it relative to the assets folder, with {assets}, or as an absolute path.');
  return file.trim();
}

/** The inset a step shows. */
export interface StepInset {
  source: InsetSource;
  position?: InsetPosition;
  size?: number;
  caption?: string;
}

/** Options of {@link Step.inset}. */
export interface InsetOptions {
  /** Where, or left out for the project's `look.inset.position`. */
  position?: InsetPosition;
  /** How wide, as a share of the film's width (0.05 to 0.9), or left out for `look.inset.size`. */
  size?: number;
  /** A line under the picture. */
  caption?: string;
}

const MIN_INSET = 0.05;
const MAX_INSET = 0.9;

export class Step {
  private readonly cues = new Map<string, string[]>();
  private readonly chapters = new Map<string, string>();
  private readonly order: string[] = [];

  private condition: (() => boolean) | undefined;
  private holdsBeforeActing = true;
  private ownTiming: 'show-first' | 'act-last' | undefined;
  private closesUp = false;
  private holdMs = 0;
  private insetFrame: StepInset | undefined;
  private anchorId: string | undefined;
  private sinceVersion: string | undefined;
  private clipFile: string | undefined;
  private clipSeconds: number | undefined;
  private agenda = false;
  private readonly covers: Redaction[] = [];

  /** The steps an off-camera part was made of, flattened when the story was read. */
  private parts: readonly Step[] | undefined;

  private constructor(readonly kind: StepKind, readonly action: Action) {}

  /** A step that does something on screen — the common case. */
  static do(action: Action): Step {
    if (typeof action !== 'function') throw new TypeError('cueline: Step.do needs the action to play.');
    return new Step('action', action);
  }

  /** A step with no action: the viewer stays on a still frame for the length of the sentence. */
  static still(): Step {
    return new Step('still', () => undefined);
  }

  /**
   * A video (mp4, webm, mov, gif) or an HTML page played full-frame in place of the screen, with the
   * step's narration over it. The renderer splices it in; nothing happens in the recording.
   */
  static clip(file: string, seconds?: number): Step {
    if (typeof file !== 'string' || file.trim().length === 0)
      throw new Error(
        'cueline: a clip needs a file to play. Name it relative to the project\'s assets folder, with {assets}, or as an absolute path.',
      );
    checkSeconds(seconds, 'A clip has to last some time.');

    const step = new Step('clip', () => undefined);
    step.clipFile = file.trim();
    step.clipSeconds = seconds;
    step.holdsBeforeActing = false;
    return step;
  }

  /** A slate of the chapters still to come, drawn by Cueline when the film is cut. */
  static agenda(seconds?: number): Step {
    checkSeconds(seconds, 'An agenda has to stay up some time.');

    const step = new Step('clip', () => undefined);
    step.agenda = true;
    step.clipSeconds = seconds;
    step.holdsBeforeActing = false;
    return step;
  }

  /**
   * Work the viewer has no reason to watch: it runs, takes no number, says nothing, and its time is
   * cut out of the film. Given steps (whole parts of other stories), they are played at setting-up
   * speed as one cut; a step switched off by `when` is skipped here too.
   */
  static offCamera(action: Action): Step;
  static offCamera(...parts: readonly (readonly Step[])[]): Step;
  static offCamera(...given: unknown[]): Step {
    if (given.length === 1 && typeof given[0] === 'function') return new Step('offCamera', given[0] as Action);

    const steps = given.flatMap((part, n) => {
      if (!Array.isArray(part))
        throw new TypeError(`cueline: part ${n + 1} of ${given.length} handed to offCamera is not a list of steps.`);
      return part as Step[];
    });

    // A real action as well, for anyone who calls it: every part that runs, in order, nested parts
    // included. The runners walk `offCameraParts` themselves, so a Cypress part is asked whether it
    // runs when it comes up rather than when the commands are queued.
    const step = new Step('offCamera', async () => {
      for (const part of steps) if (part.runs()) await part.action();
    });
    step.parts = steps;

    // A part that covers something on camera covers it off camera too: its data stays on screen after
    // the setting-up is cut out — the signed-in name in the corner of every later step.
    for (const part of steps) step.covers.push(...part.covers);

    return step;
  }

  /** The steps of an off-camera part, or undefined for a step that is its own action. */
  get offCameraParts(): readonly Step[] | undefined {
    return this.parts;
  }

  /** Adds narration in one language; every call appends paragraphs. */
  cue(language: string, ...paragraphs: string[]): this {
    const key = normalize(language);

    if (this.kind === 'offCamera')
      throw new Error(
        'cueline: an off-camera step cannot be narrated: it has no step number and its time is cut out of the film, so the line would be synthesised and then silently dropped. Use Step.still() if the viewer is meant to hear something here.',
      );

    const lines = this.lines(key);

    for (const paragraph of paragraphs) {
      if (typeof paragraph !== 'string' || paragraph.trim().length === 0)
        throw new Error(
          'cueline: a narration paragraph cannot be empty — it would become an empty audio clip, and silence in the middle of a film is indistinguishable from a bug.',
        );
      lines.push(paragraph.trim());
    }

    return this;
  }

  /** Marks this step as the start of a chapter, in one language. The first chapter is the film's title. */
  chapter(language: string, title: string): this {
    const key = normalize(language);

    if (this.kind === 'offCamera')
      throw new Error(
        'cueline: an off-camera step cannot open a chapter: it has no place on the film\'s timeline, so the chapter would have no start.',
      );
    if (typeof title !== 'string' || title.trim().length === 0) throw new Error('cueline: a chapter title cannot be empty.');
    if (this.chapters.has(key))
      throw new Error(
        `cueline: this step already opens a chapter in '${key}'. A step starts at most one chapter per language; a second call is a mistake rather than more content — unlike cue, which appends.`,
      );

    this.track(key);
    this.chapters.set(key, title.trim());
    return this;
  }

  /** Act at once, without waiting for the narrator to catch up — for what will not be there in a moment. */
  fleeting(): this {
    this.holdsBeforeActing = false;
    return this;
  }

  /**
   * Act as the sentence starts, whatever `look.timing` says — for a click that shows something the
   * sentence then talks about. Rarely needed: a step that does not move the pointer already acts first.
   */
  actFirst(): this {
    this.ownTiming = 'show-first';
    return this;
  }

  /**
   * End the action with the sentence, whatever `look.timing` says — for an instruction carried out
   * without the pointer. Rarely needed: a step that moves the pointer already acts last.
   */
  actLast(): this {
    this.ownTiming = 'act-last';
    return this;
  }

  /** Close in on what this step touches. */
  closeUp(): this {
    if (this.kind === 'offCamera')
      throw new Error(
        'cueline: an off-camera step cannot be a close-up: its time is cut out of the film, so there would be nothing to close in on.',
      );
    this.closesUp = true;
    return this;
  }

  /** How much longer the step stays on screen once its action and its sentence are done, in milliseconds. */
  hold(ms: number): this {
    if (this.kind === 'offCamera')
      throw new Error(
        'cueline: an off-camera step cannot be held: its time is cut out of the film, so holding it would only make the recording longer and the film exactly as it was.',
      );
    if (!Number.isInteger(ms) || ms < 0) throw new RangeError('cueline: a step is held for a whole number of milliseconds, at least 0.');
    this.holdMs = ms;
    return this;
  }

  /** A small picture in a corner of the film for as long as this step lasts. A string is a file. */
  inset(source: InsetSource | string, options: InsetOptions = {}): this {
    const picture = typeof source === 'string' ? InsetSource.file(source) : source;

    if (!(picture instanceof InsetSource)) throw new TypeError('cueline: an inset is a file name or an InsetSource.');
    if (this.kind === 'offCamera')
      throw new Error(
        'cueline: an off-camera step cannot show an inset: its time is cut out of the film, so the picture would never be seen.',
      );
    if (this.insetFrame)
      throw new Error(
        'cueline: this step already shows an inset. A step shows at most one; a second picture belongs to a step of its own.',
      );

    const { size } = options;
    if (size !== undefined && (Number.isNaN(size) || size < MIN_INSET || size > MAX_INSET))
      throw new RangeError(`cueline: an inset is between ${MIN_INSET} and ${MAX_INSET} of the film's width.`);

    const caption = options.caption?.trim();
    this.insetFrame = { source: picture, position: options.position, size, caption: caption ? caption : undefined };
    return this;
  }

  /** Names this step for links into the written guide: lower-case letters, digits and hyphens. */
  anchor(id: string): this {
    if (this.kind === 'offCamera')
      throw new Error('cueline: an off-camera step cannot be linked to: it is in neither the film nor the guide.');
    if (typeof id !== 'string' || !/^[a-z0-9]+(?:-[a-z0-9]+)*$/.test(id.trim()))
      throw new Error(
        `cueline: "${id}" cannot be an anchor. Use lower-case letters, digits and single hyphens, such as "export-csv".`,
      );
    this.anchorId = id.trim();
    return this;
  }

  /** Marks the chapter this step opens as new in a release. */
  since(version: string): this {
    if (typeof version !== 'string' || version.trim().length === 0)
      throw new Error('cueline: a release needs a name, such as "2.4".');
    if (this.kind === 'offCamera')
      throw new Error(
        'cueline: an off-camera step cannot be new in a release: it opens no chapter and is cut out of the film, so there would be nothing to show.',
      );
    this.sinceVersion = version.trim();
    return this;
  }

  /**
   * Covers something from this step to the end of the story — in the film, the guide's pictures and
   * every inset. A function is an element it finds (`() => page.getByTestId('email')` in Playwright
   * Test); otherwise a {@link Redaction}. Covered only on a run somebody watches — a film or the
   * guide's pictures — and from before the step's action, whether or not the step runs.
   */
  redact(what: Redaction | (() => unknown)): this {
    if (typeof what === 'function') this.covers.push(Redaction.element(what));
    else if (what instanceof Redaction) this.covers.push(what);
    else
      throw new TypeError(
        'cueline: redact takes a function that finds the element, such as () => page.getByTestId("email"), or a Redaction.',
      );
    return this;
  }

  /** What this step covers from now on, in the order it was asked for. */
  get redactions(): readonly Redaction[] {
    return this.covers;
  }

  /** Run this step only when the condition holds, asked when the step comes up. Keeps its number. */
  when(condition: () => boolean): this {
    if (typeof condition !== 'function') throw new TypeError('cueline: when needs a function to ask.');
    this.condition = condition;
    return this;
  }

  /** Languages this step says anything in, in first-seen order. */
  get languages(): readonly string[] {
    return this.order;
  }

  /** Narration paragraphs in one language, or empty. */
  cuesFor(language: string): readonly string[] {
    return this.cues.get(normalize(language)) ?? [];
  }

  /** The chapter this step opens in one language, or undefined. */
  chapterFor(language: string): string | undefined {
    return this.chapters.get(normalize(language));
  }

  /** Whether the step runs: true unless `when` says otherwise. */
  runs(): boolean {
    return this.condition ? this.condition() !== false : true;
  }

  get waitsBeforeActing(): boolean {
    return this.holdsBeforeActing;
  }

  /** Where this step's action falls in its sentence, or undefined for `look.timing`. */
  get timing(): 'show-first' | 'act-last' | undefined {
    return this.ownTiming;
  }

  get isCloseUp(): boolean {
    return this.closesUp;
  }

  get heldMs(): number {
    return this.holdMs;
  }

  get insetShown(): StepInset | undefined {
    return this.insetFrame;
  }

  get anchorName(): string | undefined {
    return this.anchorId;
  }

  get release(): string | undefined {
    return this.sinceVersion;
  }

  get clip(): string | undefined {
    return this.clipFile;
  }

  get clipLength(): number | undefined {
    return this.clipSeconds;
  }

  get isAgenda(): boolean {
    return this.agenda;
  }

  private lines(language: string): string[] {
    let lines = this.cues.get(language);
    if (!lines) {
      this.track(language);
      lines = [];
      this.cues.set(language, lines);
    }
    return lines;
  }

  private track(language: string): void {
    if (!this.cues.has(language) && !this.chapters.has(language)) this.order.push(language);
  }
}

function checkSeconds(seconds: number | undefined, message: string): void {
  if (seconds !== undefined && (typeof seconds !== 'number' || Number.isNaN(seconds) || seconds <= 0))
    throw new RangeError('cueline: ' + message);
}

/**
 * Language tags are trimmed and put in their canonical BCP 47 form: `en` and `EN`, or `pt_br` and
 * `pt-BR`, must not become two films. A typo is kept lower-cased; the renderer refuses it against
 * the project's languages, as the .NET SDK does.
 */
function normalize(language: string): string {
  if (typeof language !== 'string' || language.trim().length === 0) throw new Error('cueline: a language tag cannot be empty.');
  const trimmed = language.trim();
  return canonicalLanguage(trimmed) ?? trimmed.toLowerCase();
}

/**
 * How long a step may wait so that its action ends with its sentence: the sentence less the measured
 * action, or zero before a render has measured both and for a fleeting step. Where the wait is spent
 * is `look.timing` (or the step's actFirst() / actLast()).
 */
export function owedToTheNarrator(
  step: Step,
  n: number,
  narration: Map<number, number> | undefined,
  actions: Map<number, number> | undefined,
): number {
  if (!step.waitsBeforeActing || !narration || !actions) return 0;
  const said = narration.get(n);
  const took = actions.get(n);
  return said !== undefined && took !== undefined ? Math.max(0, said - took) : 0;
}
