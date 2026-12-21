import { toJson, type JsonValue } from './json';
import { parseSetting } from './layers';
import { canonicalLanguage } from './language';
import { slugFrom } from './slug';
import { Step } from './step';

/** The contract version every file carries. */
export const CONTRACT_VERSION = '0.1';

/** What a story says about itself — the .NET SDK's `[CuelineStory]` and `[CuelineMeta]`. */
export interface StoryOptions {
  /** What the story publishes as; made from `name` when left out. */
  slug?: string;
  /** Where the story stands in its series; 0 for no particular place. */
  order?: number;
  /** The film starts after this step, inclusive: the steps up to it are played and cut out. */
  skipUntilStep?: number;
  /** Filmed once per language (the interface is translated) rather than once and dubbed. */
  perLanguage?: boolean;
  /**
   * The film's title in every language — the .NET SDK's `[CuelineStory(Title = ...)]`. Declared, it
   * wins over the first chapter; left out, the title is the first chapter in each language, else the slug.
   */
  title?: string;
  /**
   * What the film is about, in a sentence or two, as plain text — the .NET SDK's
   * `[CuelineStory(Description = ...)]` as one text for every language, `[CuelineDescription(lang, ...)]` as
   * a map by language. Left out for a language, the cut takes the first paragraph of the narration there.
   */
  description?: string | Readonly<Record<string, string>>;
  /** Whatever else the story says about itself, by name. Cueline reads none of it. */
  meta?: Readonly<Record<string, string>>;
  /** The release the whole story is new in. */
  since?: string;
  /**
   * The line of films the story is in — a name from `"lines"` in cueline.json — the .NET SDK's
   * `[CuelineStory(Line = ...)]`. Left out, the project's default line, or none.
   */
  line?: string;
  /**
   * Settings of cueline.json this story changes for its own films — the .NET SDK's `[CuelineSetting]`:
   * a dotted key, then its value, read the way the key is (`'capture.width': 1280`,
   * `'look.highlight': 'outline'`, `'look.outro': null` to switch it off; an object or a list as JSON
   * text). Laid over the file after the line. Only what may differ per film can be set here.
   */
  settings?: Readonly<Record<string, string | number | boolean | null>>;
}

/** One position of a read story: its number (none for off-camera work) and its step. */
export interface StoryStep {
  n: number | undefined;
  step: Step;
}

/** A story as it reads, with no browser: its steps numbered and its languages collected. */
export class Story {
  readonly slug: string;
  readonly order: number;
  readonly skipUntilStep: number;
  readonly perLanguage: boolean;
  readonly title: string | undefined;
  /** The description declared for every language, if any. Prefer `descriptionFor`. */
  readonly description: string | undefined;
  /** The descriptions declared for single languages, by language. Prefer `descriptionFor`. */
  readonly descriptions: Readonly<Record<string, string>>;
  readonly meta: Readonly<Record<string, string>>;
  readonly since: string | undefined;
  readonly line: string | undefined;
  /** The story's own settings, as text, sorted by key — what steps.json carries. */
  readonly settings: Readonly<Record<string, string | null>>;
  readonly steps: readonly StoryStep[];
  readonly languages: readonly string[];

  constructor(name: string, options: StoryOptions, steps: readonly Step[]) {
    if (!Array.isArray(steps)) throw new TypeError(`cueline: story '${name}' did not return a list of steps.`);

    for (const [i, step] of steps.entries()) {
      if (!(step instanceof Step))
        throw new TypeError(`cueline: position ${i + 1} of story '${name}' is not a Step. Build steps with Step.do, Step.still, …`);
    }

    this.slug = options.slug?.trim() || slugFrom(name);
    if (/[\\/]/.test(this.slug)) throw new Error(`cueline: the slug '${this.slug}' names a folder, so it holds no slash.`);

    this.order = options.order ?? 0;
    this.perLanguage = options.perLanguage ?? false;
    this.title = options.title;
    [this.description, this.descriptions] = descriptionsOf(this.slug, options.description);
    this.since = options.since?.trim() ? options.since.trim() : undefined;
    this.meta = sorted(options.meta ?? {});
    this.line = options.line?.trim() ? options.line.trim() : undefined;
    this.settings = settingsOf(this.slug, options.settings ?? {});

    let next = 1;
    this.steps = steps.map(step => ({ n: step.kind === 'offCamera' ? undefined : next++, step }));
    this.languages = collect(steps);

    const skip = options.skipUntilStep ?? 0;
    const numbered = next - 1;

    if (!Number.isInteger(skip) || skip < 0) throw new RangeError('cueline: skipUntilStep cannot be negative.');
    if (skip > numbered)
      throw new RangeError(
        `cueline: story '${this.slug}' asks to cut everything up to step ${skip}, but it only has ${numbered}. Cutting the whole film is never what someone meant — this is what a removed step looks like when the option was left behind.`,
      );

    this.skipUntilStep = skip;

    this.checkLanguages();
    this.checkAgendas();
    this.checkReleases();
    this.checkAnchors();
    this.checkMarkedWords();
  }

  /**
   * The title in a language: the declared title, else its first chapter there, else the slug. A
   * declared title wins over a chapter, as in the .NET SDK.
   */
  titleFor(language: string): string {
    if (this.title !== undefined && this.title.trim().length > 0) return this.title;
    for (const { step } of this.steps) {
      const chapter = step.chapterFor(language);
      if (chapter !== undefined) return chapter;
    }
    return this.slug;
  }

  /**
   * What the film is about in a language, as the story declares it: the description for that language,
   * else the one for every language, else undefined — the cut then takes the first paragraph of the
   * narration. As in the .NET SDK.
   */
  descriptionFor(language: string): string | undefined {
    const key = canonicalLanguage(language) ?? language;
    return Object.prototype.hasOwnProperty.call(this.descriptions, key) ? this.descriptions[key] : this.description;
  }

  /** Every language the story names is a language code: a typo stops the story here, with its step, as in .NET. */
  private checkLanguages(): void {
    for (const { n, step } of this.steps) {
      const wrong = step.languages.find(language => canonicalLanguage(language) === undefined);
      if (wrong !== undefined)
        throw new Error(
          `cueline: step ${n ?? '(off camera)'} of '${this.slug}' speaks in '${wrong}', which is not a language code. Write a BCP 47 code such as "en", "pl" or "en-GB" in cue(...) and chapter(...).`,
        );
    }
  }

  private checkAgendas(): void {
    this.steps.forEach(({ n, step }, i) => {
      if (!step.isAgenda) return;
      for (const language of this.languages) {
        if (!this.steps.slice(i + 1).some(s => s.step.chapterFor(language) !== undefined))
          throw new Error(
            `cueline: step ${n} of '${this.slug}' is an agenda, but no chapter follows it in '${language}'. An agenda lists the chapters after it; open them with Step.chapter("${language}", ...) on the steps that start them.`,
          );
      }
    });
  }

  private checkReleases(): void {
    for (const { n, step } of this.steps) {
      if (step.release === undefined) continue;
      if (step.languages.every(language => step.chapterFor(language) === undefined))
        throw new Error(
          `cueline: step ${n} of '${this.slug}' is marked as new in ${step.release}, but it opens no chapter. Mark the step that opens the new chapter, or the whole story with { since: "${step.release}" }.`,
        );
    }
  }

  /**
   * A word marked with [[at:...]] asks the run to do something when it is said (.At() in .NET). The
   * TypeScript runners cannot do that yet, so the mark is refused here rather than said and ignored.
   */
  private checkMarkedWords(): void {
    for (const { n, step } of this.steps) {
      for (const language of step.languages) {
        if (step.cuesFor(language).some(cue => cue.includes('[[at:')))
          throw new Error(
            `cueline: step ${n} of '${this.slug}' marks a word with [[at:...]] in '${language}'. Acting on a marked word is not in the TypeScript package yet; take the mark out, or light the element in the step's action.`,
          );
      }
    }
  }

  private checkAnchors(): void {
    const seen = new Map<string, number | undefined>();
    for (const { n, step } of this.steps) {
      const id = step.anchorName;
      if (id === undefined) continue;
      if (/^step-\d+$/.test(id))
        throw new Error(
          `cueline: step ${n} of '${this.slug}' is anchored as "${id}", which is how an unnamed step's number is written. Name it after what it does, such as "export-csv".`,
        );
      if (seen.has(id))
        throw new Error(
          `cueline: steps ${seen.get(id)} and ${n} of '${this.slug}' are both anchored as "${id}". A link leads to one step; give each its own name.`,
        );
      seen.set(id, n);
    }
  }
}

function collect(steps: readonly Step[]): string[] {
  const order: string[] = [];
  for (const step of steps) for (const language of step.languages) if (!order.includes(language)) order.push(language);
  return order;
}

/**
 * A story's settings as steps.json writes them: values as text, sorted by key, each checked against
 * cueline.json's keys now — an unknown key, one a story may not set, a value the key cannot take, or
 * a key set twice stops the story before anything is said or recorded.
 */
export function settingsOf(
  slug: string,
  settings: Readonly<Record<string, string | number | boolean | null>>,
): Record<string, string | null> {
  const out: Record<string, string | null> = {};
  const seen = new Set<string>();

  const keys = Object.keys(settings).map(raw => [raw.trim(), raw] as const);

  for (const [key, raw] of keys.sort(([a], [b]) => (a < b ? -1 : a > b ? 1 : 0))) {
    if (key.length === 0) throw new Error(`cueline: story '${slug}' has a setting with no key.`);
    if (seen.has(key.toLowerCase()))
      throw new Error(`cueline: story '${slug}' sets '${key}' twice. A setting has one value for a film; keep one.`);
    seen.add(key.toLowerCase());

    const value = settings[raw];
    const text =
      value === null || value === undefined ? null
        : typeof value === 'object' ? JSON.stringify(value)
          : String(value);

    try {
      parseSetting(key, text);
    } catch (error) {
      throw new Error(`cueline: story '${slug}': ${(error as Error).message.replace(/^cueline: /, '')}`);
    }

    out[key] = text;
  }

  return out;
}

/**
 * A story's description as given: one text for every language, or one per language with each code in its
 * canonical form. An empty text, a code that is not a language and one language given twice are refused,
 * as the .NET SDK refuses them.
 */
function descriptionsOf(
  slug: string,
  description: string | Readonly<Record<string, string>> | undefined,
): [string | undefined, Record<string, string>] {
  if (description === undefined || description === null) return [undefined, {}];

  if (typeof description === 'string') return [description.trim().length > 0 ? description.trim() : undefined, {}];

  if (typeof description !== 'object' || Array.isArray(description))
    throw new TypeError(`cueline: the description of '${slug}' is neither a text nor a map of texts by language.`);

  const given: Record<string, string> = {};

  for (const raw of Object.keys(description)) {
    const language = canonicalLanguage(raw.trim());
    if (language === undefined)
      throw new Error(
        `cueline: '${slug}' has a description in '${raw}', which is not a language code. Write a BCP 47 code such as "en", "pl" or "en-GB".`,
      );

    const text = description[raw];
    if (typeof text !== 'string' || text.trim().length === 0)
      throw new Error(`cueline: the description of '${slug}' in '${language}' is empty. Write a sentence or two, or leave the language out.`);

    if (Object.prototype.hasOwnProperty.call(given, language))
      throw new Error(
        `cueline: '${slug}' declares its description in '${language}' twice: "${given[language]}" and "${text.trim()}". A film has one description in a language; keep one.`,
      );

    given[language] = text.trim();
  }

  return [undefined, given];
}

function sorted(meta: Readonly<Record<string, string>>): Record<string, string> {
  const out: Record<string, string> = {};
  // Ordinal, as the .NET SDK sorts: by UTF-16 code unit.
  for (const key of Object.keys(meta).sort((a, b) => (a < b ? -1 : a > b ? 1 : 0))) {
    if (typeof meta[key] !== 'string') throw new TypeError(`cueline: meta '${key}' is not a string.`);
    out[key] = meta[key];
  }
  return out;
}

/** `steps.json` of a story: the file the conformance cases hold every SDK to, byte for byte. */
export function stepsJson(story: Story): string {
  const titles: Record<string, string> = {};
  const descriptions: Record<string, string> = {};
  for (const language of story.languages) {
    titles[language] = story.titleFor(language);
    const description = story.descriptionFor(language);
    if (description !== undefined) descriptions[language] = description;
  }

  const document: Record<string, JsonValue> = {
    cueline: CONTRACT_VERSION,
    slug: story.slug,
    order: story.order,
    skipUntilStep: story.skipUntilStep,
    perLanguage: story.perLanguage,
    languages: [...story.languages],
    titles,
    steps: story.steps.map(describe),
    meta: Object.keys(story.meta).length > 0 ? { ...story.meta } : undefined,
    since: story.since,
    line: story.line,
    settings: Object.keys(story.settings).length > 0 ? { ...story.settings } : undefined,
    descriptions: Object.keys(descriptions).length > 0 ? descriptions : undefined,
  };

  return toJson(document);
}

function describe({ n, step }: StoryStep): JsonValue {
  const inset = step.insetShown;

  return {
    n,
    kind: step.kind,
    lines: lines(step),
    closeUp: step.isCloseUp ? true : undefined,
    holdMs: step.heldMs > 0 ? step.heldMs : undefined,
    inset: inset
      ? {
          source: inset.source.kind,
          file: inset.source.file,
          position: inset.position,
          size: inset.size,
          caption: inset.caption,
        }
      : undefined,
    clip: step.clip,
    clipSeconds: step.clipLength,
    agenda: step.isAgenda ? true : undefined,
    since: step.release,
    anchor: step.anchorName,
  };
}

function lines(step: Step): JsonValue {
  if (step.languages.length === 0) return undefined;

  const out: Record<string, JsonValue> = {};
  for (const language of step.languages) {
    const cues = step.cuesFor(language);
    out[language] = { chapter: step.chapterFor(language), cues: cues.length > 0 ? [...cues] : undefined };
  }
  return out;
}

/** One entry of `stories.json`. */
export function storyEntry(story: Story, firstLanguage: string | undefined): Record<string, JsonValue> {
  const language = firstLanguage ?? story.languages[0];
  return {
    slug: story.slug,
    order: story.order !== 0 ? story.order : undefined,
    title: language !== undefined ? story.titleFor(language) : story.title,
    line: story.line,
    settings: Object.keys(story.settings).length > 0 ? { ...story.settings } : undefined,
  };
}
