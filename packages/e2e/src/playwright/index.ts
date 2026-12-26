/**
 * Cueline for Playwright Test: a story is a Playwright test whose lines are wrapped in steps with
 * their narration. Run by `npx playwright test` it is an ordinary test; run by `cueline render` it
 * describes itself, measures itself and films itself, following the recording contract.
 *
 * ```ts
 * import { test } from '@playwright/test';
 * import { story, Step } from '@cueline/e2e/playwright';
 *
 * story(test, 'SigningIn', { url: 'http://localhost:3000' }, ({ page, camera }) => [
 *   Step.do(() => camera.type(page.getByLabel('Email'), 'tom@example.com'))
 *     .cue('en', 'Tom types his address.')
 *     .redact(() => page.getByLabel('Email')),
 * ]);
 * ```
 */
import * as path from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';

import type { Browser, BrowserContext, BrowserContextOptions, Page, TestInfo, TestType } from '@playwright/test';

import { plays, readEnvironment, runLanguage, runMode, type RunEnvironment, type RunMode } from '../core/contract';
import { owedToTheNarrator, Step, type Box, type InsetPicture } from '../core/step';
import { slugFrom } from '../core/slug';
import { settingsOf, Story, stepsJson, storyEntry, type StoryOptions } from '../core/story';
import {
  actionsJson,
  controlCrop,
  controlFileFor,
  FAST,
  insetFileFor,
  redactionsJson,
  STILL_SETTLE_MS,
  stillFileFor,
  stillsJson,
  timelineJson,
  type Cut,
  type PlayedStep,
  type Tempo,
} from '../core/timeline';
import { DEFAULT_REDACT, type ProjectSettings } from '../core/project';
import { FAILURE_FILE, FAILURE_SCREENSHOT, failureJson, messageOf, reportsFailure, type FailedStep } from '../core/failure';
import { addStory, fingerprint, prepareOut, readSettings, writeBytes, writeText } from '../node/files';
import { Camera, draw, type Scene } from './camera';
import { Redactor } from './redactor';
import { Takes } from './takes';

export * from '../index';
export { Camera } from './camera';
export { Inset } from './inset';

/** What a Playwright story is told besides what every story says about itself. */
export interface PlaywrightStoryOptions extends StoryOptions {
  /** The address the browser opens before the first step; `url` in cueline.json when left out. */
  url?: string | ((language: string) => string);
  /** Options of every browser context the story opens; the size and the recording are Cueline's. */
  contextOptions?: BrowserContextOptions | ((language: string) => BrowserContextOptions);
  /** How long the clapperboard stays up before the first step of each take. */
  slateHoldMs?: number;
}

/** Where a story is played. Everything on it may be used only inside a step's action. */
export interface Stage {
  /** The page being filmed; after `newTake()`, the new one. */
  readonly page: Page;
  /** Its browser context. */
  readonly context: BrowserContext;
  /** The browser. */
  readonly browser: Browser;
  /** Puts locators on camera: cursor, light and the box the close-up is framed on. */
  readonly camera: Camera;
  /** The language being filmed: CUELINE_LANG, else the project's first language, else `en`. */
  readonly language: string;
  /** Playwright's information about the running test. */
  readonly testInfo: TestInfo;
  /** Whether anybody will watch this run (a film, a measurement, the guide's pictures), not a plain test run. */
  readonly audience: boolean;
  /** Closes this take and opens a fresh browser context: new storage, a new video, a new clapperboard. */
  newTake(): Promise<void>;
}

/**
 * Registers a story as a Playwright test named by its slug. `build` returns the steps; it runs once
 * with no browser when the story is described, so everything that touches the page belongs inside
 * a step's action.
 */
export function story(
  test: TestType<any, any>,
  name: string,
  options: PlaywrightStoryOptions,
  build: (stage: Stage) => Step[],
): void {
  const environment = readEnvironment(n => process.env[n]);
  const slug = options.slug?.trim() || slugFrom(name);

  if (!plays(environment, slug)) return;

  // As the command line will say and cut it: the story's line and its own settings over cueline.json.
  const settings = readSettings(environment.project, { line: options.line, settings: settingsOf(slug, options.settings ?? {}) });
  const language = runLanguage(environment, settings);

  if (environment.kind === 'describe' || environment.kind === 'list') {
    test(slug, async ({}, testInfo: TestInfo) => {
      const read = new Story(name, options, build(unplayable(language, testInfo)));

      if (environment.kind === 'describe') writeText(environment.work!, 'steps.json', stepsJson(read));
      else await addStory(environment.out!, storyEntry(read, settings.languages[0]));
    });
    return;
  }

  test(slug, async ({ browser }: { browser: Browser }, testInfo: TestInfo) => {
    if (environment.kind !== 'plain') testInfo.setTimeout(0);

    const run = new Run(environment, settings, options, browser, testInfo, language);
    const read = new Story(name, options, build(run.stage));

    await run.play(read);
  });
}

/** One run of a story in the browser. */
class Run implements Scene {
  readonly marks: Box[] = [];
  pointerCueMs = 0;
  readonly stage: Stage;
  readonly camera: Camera;
  readonly audience: boolean;
  readonly highlight: ProjectSettings['highlight'];
  readonly scroll: ProjectSettings['scroll'];
  readonly outline: ProjectSettings['outline'];

  tempo: Tempo;

  private readonly mode: RunMode;
  private readonly origin = performance.now();
  private readonly takes: Takes;
  private readonly insets = new Map<number, Uint8Array>();
  /**
   * Covers data on a run whose picture leaves the browser — a film, the guide's stills, or the
   * failure.png of a measuring run — whatever its tempo.
   */
  private readonly redactor: Redactor | undefined;
  /** The step the run stopped on, with its message as thrown, for failure.json. */
  private failed: { step: FailedStep; message: string } | undefined;

  constructor(
    private readonly environment: RunEnvironment,
    private readonly settings: ProjectSettings,
    options: PlaywrightStoryOptions,
    browser: Browser,
    testInfo: TestInfo,
    readonly language: string,
  ) {
    const kind = environment.kind;
    this.mode = runMode(kind);
    this.audience = this.mode.audience;
    this.tempo = this.mode.tempo;
    this.highlight = settings.highlight;
    this.scroll = settings.scroll;
    this.outline = settings.outline;
    this.camera = new Camera(() => this);
    this.redactor = reportsFailure(kind) ? new Redactor(settings.redact ?? DEFAULT_REDACT) : undefined;

    const takes = new Takes(browser, testInfo, settings, options, language, this.mode, path.join(environment.out ?? '', 'record'), this.redactor, () => this.now());
    this.takes = takes;

    const page = new Proxy({} as Page, {
      get(_, property) {
        const target = takes.open.page;
        const value = Reflect.get(target, property, target);
        return typeof value === 'function' ? value.bind(target) : value;
      },
    });

    this.stage = {
      page,
      get context() {
        return takes.open.context;
      },
      browser,
      camera: this.camera,
      language,
      testInfo,
      audience: this.audience,
      newTake: () => takes.newTake(),
    };
  }

  get page(): Page {
    return this.takes.open.page;
  }

  private get out(): string {
    return this.environment.out!;
  }

  private now(): number {
    return Math.trunc(performance.now() - this.origin);
  }

  async play(story: Story): Promise<void> {
    const { narration, actions } = prepareOut(this.environment);

    const steps: PlayedStep[] = [];
    const cuts: Cut[] = [];
    let failed = false;

    try {
      await this.takes.openTake();
      await this.playSteps(story, steps, cuts, narration, actions);
    } catch (error) {
      failed = true;
      // Before the take is closed, so the screenshot shows the page as the step left it.
      await this.reportFailure(story, error);
      throw error;
    } finally {
      // Closed whatever happened, so the browser and the video are let go; a failure to close is
      // reported only when it is the only failure, never in place of the step's own.
      try {
        await this.takes.closeTake();
      } catch (error) {
        if (!failed) throw error;
      }
    }

    this.writeOutputs(steps, cuts);
  }

  /** What the run hands the command line: measured actions, the timeline and its insets, the stills, the count of covers. */
  private writeOutputs(steps: PlayedStep[], cuts: Cut[]): void {
    const { kind, work } = this.environment;

    if (kind === 'measure') writeText(work!, 'actions.json', actionsJson(steps, fingerprint(work!)));

    if (this.mode.filming) {
      for (const [n, png] of this.insets) writeBytes(path.join(this.out, insetFileFor(n)), png);
      writeText(this.out, 'timeline.json', timelineJson(steps, cuts, this.takes.done));
    }

    if (kind === 'frames') writeText(this.out, 'stills.json', stillsJson(steps));

    const places = this.redactor?.coveredPlaces;
    // A measuring run covers only for its failure.png; it reports nothing.
    if (places !== undefined && kind !== 'measure')
      writeText(this.out, 'redactions.json', redactionsJson(places, this.redactor!.unreadSelectors, this.redactor!.warnings));
  }

  private async playSteps(
    story: Story,
    played: PlayedStep[],
    cuts: Cut[],
    narration: Map<number, number> | undefined,
    actions: Map<number, number> | undefined,
  ): Promise<void> {
    // Whatever was touched before the story began is not the first step's.
    this.marks.length = 0;

    for (const [i, { n, step }] of story.steps.entries()) {
      try {
        // Before anything else the step does, and whether or not it runs: a cover is a promise about
        // what the film will not show, and the step that makes the data appear is usually the very one
        // that asks for it.
        if (this.redactor && step.redactions.length > 0) await this.redactor.add(step.redactions, n === undefined ? `off-camera step at position ${i + 1}` : `step ${n}`);

        if (n === undefined) {
          cuts.push(await this.offCamera(step));
          continue;
        }

        if (!step.runs()) continue;

        played.push(await this.playStep(step, n, narration, actions));
      } catch (error) {
        // The innermost step that saw it is the one it came out of; its message as it was thrown.
        this.failed ??= { step: { n, position: i + 1, step }, message: messageOf(error) };
        if (error instanceof Error && !error.message.includes('(cueline: '))
          error.message += ` (cueline: in ${n === undefined ? 'off-camera work' : `step ${n}`} of '${story.slug}')`;
        throw error;
      }
    }
  }

  /**
   * Writes where the run stopped (failure.json, and failure.png of the page), on a run the command line
   * asked for. Never throws: the story's own error is what the run is about to report, and a second one
   * from here would hide it.
   */
  private async reportFailure(story: Story, error: unknown): Promise<void> {
    const kind = this.environment.kind;
    if (!reportsFailure(kind)) return;

    try {
      let screenshot: string | undefined;
      const page = this.takes.page;

      if (page && !page.isClosed()) {
        try {
          // A cover that cannot be brought up to date means no picture rather than an uncovered one.
          await this.redactor?.refresh();
          await page.screenshot({ path: path.join(this.out, FAILURE_SCREENSHOT), timeout: 5_000 });
          screenshot = FAILURE_SCREENSHOT;
        } catch {
          // A page already gone has no picture; the rest of the report still stands.
        }
      }

      const message = this.failed?.message ?? messageOf(error);
      writeText(
        this.out,
        FAILURE_FILE,
        failureJson(error, story.slug, this.environment.language, kind, this.failed?.step, message, screenshot),
      );
    } catch (written) {
      console.error(`cueline: the failure could not be written down: ${messageOf(written)}`);
    }
  }

  private async offCamera(step: Step): Promise<Cut> {
    const from = this.now();
    const tempo = this.tempo;

    // Played at setting-up speed: nobody is going to see it.
    this.tempo = FAST;

    try {
      await this.offCameraPart(step);
    } finally {
      this.tempo = tempo;
    }

    // Whatever the setting-up touched is not this film's.
    this.marks.length = 0;

    return { fromMs: from, toMs: this.now() };
  }

  /** A part of off-camera work: its own action, or every part of it that runs, nested parts included. */
  private async offCameraPart(step: Step): Promise<void> {
    const parts = step.offCameraParts;
    if (!parts) {
      await step.action();
      return;
    }
    for (const part of parts) if (part.runs()) await this.offCameraPart(part);
  }

  private async playStep(
    step: Step,
    n: number,
    narration: Map<number, number> | undefined,
    actions: Map<number, number> | undefined,
  ): Promise<PlayedStep> {
    const start = this.now();

    // A clip is spliced in by the renderer: the recording spends no time on it.
    if (step.kind === 'clip') {
      const inset = await this.capture(step, n);
      return { n, startMs: start, actionEndMs: start, endMs: this.now(), marks: this.takeMarks(), inset };
    }

    // An instruction ends with its sentence; a showing starts with it (look.timing). Under auto the
    // wait is spent by the camera before the step's first click, if it has one.
    const owed = owedToTheNarrator(step, n, narration, actions);
    const timing = step.timing ?? this.settings.timing;
    if (timing === 'act-last' && owed > 0) await delay(owed);
    this.pointerCueMs = timing === 'auto' ? owed : 0;

    try {
      await step.action();
    } finally {
      this.pointerCueMs = 0;
    }

    const acted = this.now();
    const still = await this.takeStill(step, n);
    const inset = await this.capture(step, n);

    const said = narration?.get(n);
    if (said !== undefined) {
      const remaining = said - (this.now() - start);
      if (remaining > 0) await delay(remaining);
    }

    if (step.heldMs > 0 && !still) await delay(step.heldMs);
    if (this.tempo.pauseAfterStepMs > 0) await delay(this.tempo.pauseAfterStepMs);

    // The light goes out last of all, after the beat.
    if (this.audience) await draw(() => this.page.evaluate(() => window.__cuelineLook?.release()));

    return { n, startMs: start, actionEndMs: acted, endMs: this.now(), marks: this.takeMarks(), inset, still };
  }

  private takeMarks(): Box[] {
    return this.marks.splice(0, this.marks.length);
  }

  private async takeStill(step: Step, n: number): Promise<PlayedStep['still']> {
    if (this.environment.kind !== 'frames') return undefined;

    await delay(step.heldMs + STILL_SETTLE_MS);
    await this.redactor?.refresh();

    const file = stillFileFor(n);
    await this.page.screenshot({ path: path.join(this.out, file) });

    const crop = controlCrop(this.marks, this.settings.width, this.settings.height);
    if (!crop) return { file };

    const control = controlFileFor(n);
    await this.page.screenshot({
      path: path.join(this.out, control),
      clip: { x: crop.x, y: crop.y, width: crop.w, height: crop.h },
    });

    return { file, control };
  }

  private async capture(step: Step, n: number): Promise<PlayedStep['inset']> {
    const take = step.insetShown?.source.take;
    if (!this.mode.filming || !take) return undefined;

    // Covered in the inset as in the film: it is photographed from the same screen.
    await this.redactor?.refresh();

    const picture: InsetPicture = await take();
    if (!picture) throw new Error('cueline: an inset\'s capture returned no picture.');

    this.insets.set(n, picture.png);
    return { width: picture.width, height: picture.height, highlight: picture.highlight, density: picture.density };
  }
}

/** The stage a story is read on: everything on it refuses, because no browser exists yet. */
function unplayable(language: string, testInfo: TestInfo): Stage {
  const refuse = <T extends object>(what: string): T =>
    new Proxy({} as T, {
      get() {
        throw new Error(
          `cueline: the ${what} was touched while the story was being read, before any browser exists. Everything that touches the page belongs inside a step's action, because the narration has to be readable without one.`,
        );
      },
    });

  return {
    page: refuse('page'),
    context: refuse('browser context'),
    browser: refuse('browser'),
    camera: new Camera(() => refuse('camera')),
    language,
    testInfo,
    audience: false,
    newTake: () => Promise.reject(new Error('cueline: no take is opened while the story is being read.')),
  };
}
