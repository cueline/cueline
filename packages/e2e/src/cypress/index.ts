/// <reference types="cypress" />
/**
 * Cueline for Cypress: a story is a Cypress test whose commands are wrapped in steps with their
 * narration. Run by `cypress run` it is an ordinary test; run by `cueline render` it describes itself,
 * measures itself and films itself (Cypress's own video), following the recording contract. Needs the
 * plugin in cypress.config.ts — see `@cueline/e2e/cypress/plugin`.
 *
 * ```ts
 * import { story, Step } from '@cueline/e2e/cypress';
 *
 * story('SigningIn', { url: '/' }, ({ camera }) => [
 *   Step.do(() => camera.type('input[name=email]', 'tom@example.com'))
 *     .cue('en', 'Tom types his address.'),
 * ]);
 * ```
 *
 * An action queues `cy` commands and returns nothing to wait for; a step is over when its commands are.
 */
import { plays, readEnvironment, runLanguage, runMode, type RunEnvironment, type RunMode } from '../core/contract';
import type { ProjectSettings } from '../core/project';
import { slugFrom } from '../core/slug';
import { owedToTheNarrator, Step, type Box } from '../core/step';
import { settingsOf, Story, stepsJson, storyEntry, type StoryOptions } from '../core/story';
import {
  controlCrop,
  controlFileFor,
  FAST,
  SLATE_COLOUR,
  SLATE_HOLD_MS,
  SLATE_SETTLE_MS,
  STILL_SETTLE_MS,
  stillFileFor,
  stillsJson,
  type Cut,
  type PlayedStep,
  type Tempo,
} from '../core/timeline';
import { cypressCamera, refusingCamera, type CypressCamera, type CypressScene } from './camera';
import type { Prepared } from './plugin';

export * from '../index';
export type { CypressCamera, Target } from './camera';

/** What a Cypress story is told besides what every story says about itself. */
export interface CypressStoryOptions extends StoryOptions {
  /** Where `cy.visit` goes before the first step; `url` in cueline.json, else nothing visited. */
  url?: string | ((language: string) => string);
  /** How long the clapperboard stays up before the first step. */
  slateHoldMs?: number;
}

/** Where a story is played. */
export interface CypressStage {
  /** Puts elements on camera: cursor, light and the box the close-up is framed on. */
  readonly camera: CypressCamera;
  /** The language being filmed: CUELINE_LANG, else the project's first language, else `en`. */
  readonly language: string;
}

/**
 * Registers a story as a Cypress test named by its slug. `build` returns the steps; it runs once with
 * nothing played when the story is described, so every `cy` command belongs inside a step's action.
 */
export function story(name: string, options: CypressStoryOptions, build: (stage: CypressStage) => Step[]): void {
  const environment = readEnvironment(n => {
    // Newer Cypress (16) hands public values to specs through Cypress.expose; older ones through Cypress.env.
    const value = typeof Cypress.expose === 'function' ? Cypress.expose(n) : (Cypress as unknown as OlderCypress).env(n);
    return value === undefined || value === null ? undefined : String(value);
  });
  const slug = options.slug?.trim() || slugFrom(name);

  if (!plays(environment, slug)) return;

  // What the Node half lays over cueline.json for this story, as the command line will.
  const scope = { line: options.line, settings: settingsOf(slug, options.settings ?? {}) };

  it(slug, () => {
    if (environment.kind === 'describe' || environment.kind === 'list') {
      cy.task('cueline:prepare', scope, { log: false }).then(prepared => {
        const { settings } = prepared as Prepared;
        const read = new Story(name, options, build({ camera: refusingCamera(), language: runLanguage(environment, settings) }));

        if (environment.kind === 'describe')
          cy.task('cueline:write', { folder: environment.work, name: 'steps.json', text: stepsJson(read) }, { log: false });
        else cy.task('cueline:story', { out: environment.out, entry: storyEntry(read, settings.languages[0]) }, { log: false });
      });
      return;
    }

    cy.task('cueline:prepare', scope, { log: false }).then(prepared => {
      new Run(environment, prepared as Prepared, name, options, build).play();
    });
  });
}

/** One run of a story in Cypress. */
class Run implements CypressScene {
  readonly settings: ProjectSettings;
  readonly audience: boolean;
  readonly marks: Box[] = [];
  pointerCueMs = 0;
  tempo: Tempo;

  private readonly mode: RunMode;
  private readonly narration: Map<number, number> | undefined;
  private readonly actions: Map<number, number> | undefined;
  private readonly language: string;
  private readonly played: PlayedStep[] = [];
  private readonly cuts: Cut[] = [];
  private readonly origin = performance.now();
  private slateEndedAtMs: number | undefined;

  constructor(
    private readonly environment: RunEnvironment,
    private readonly prepared: Prepared,
    private readonly name: string,
    private readonly options: CypressStoryOptions,
    private readonly build: (stage: CypressStage) => Step[],
  ) {
    this.settings = prepared.settings;
    this.narration = prepared.narration ? new Map(prepared.narration) : undefined;
    this.actions = prepared.actions ? new Map(prepared.actions) : undefined;
    this.mode = runMode(environment.kind);
    this.audience = this.mode.audience;
    this.tempo = this.mode.tempo;
    this.language = runLanguage(environment, this.settings);
  }

  private get filming(): boolean {
    return this.mode.filming;
  }

  private now(): number {
    return Math.trunc(performance.now() - this.origin);
  }

  play(): void {
    const read = new Story(this.name, this.options, this.build({ camera: cypressCamera(this), language: this.language }));

    this.refuseCovering(read);

    const scripts = this.prepared.scripts;
    const inject = [
      ...(this.filming ? [scripts['filming.js'], TICKER] : []),
      ...(this.audience ? [scripts['cursor.js'], scripts['look.js']] : []),
    ];

    // Every document the application loads gets the scripts before its own, as Playwright's init scripts.
    if (inject.length > 0) {
      cy.on('window:before:load', (win: Window) => {
        for (const script of inject) evaluate(win, script);
      });
    }

    const url = typeof this.options.url === 'function' ? this.options.url(this.language) : this.options.url ?? this.settings.url;
    if (url) cy.visit(url, { log: false });

    if (this.filming) this.clap();

    cy.then(() => {
      this.marks.length = 0;
    });

    for (const { n, step } of read.steps) {
      cy.then(() => {
        if (n === undefined) this.offCamera(step);
        else if (step.runs()) this.playStep(step, n);
      });
    }

    cy.then(() => this.finish());
  }

  /**
   * Covering data is not in the Cypress runner yet. A film or a guide's picture of a story that asks for
   * it would show exactly what it was asked to hide, so such a run stops before anything is filmed; a
   * plain, described or measured run shows nobody anything and goes on.
   */
  private refuseCovering(read: Story): void {
    const kind = this.environment.kind;
    if (kind !== 'record' && kind !== 'frames') return;

    const look = this.settings.redact;
    const asked = read.steps.some(({ step }) => step.redactions.length > 0);

    if (asked || (look && (look.selectors.length > 0 || look.patterns.length > 0)))
      throw new Error(
        `cueline: '${read.slug}' asks to cover data (${asked ? '.redact(...) on a step' : '"look.redact" in cueline.json'}), and the Cypress runner cannot cover anything yet, so the film would show it. Record this story with Playwright Test (@cueline/e2e/playwright).`,
      );
  }

  private clap(): void {
    const slate = this.prepared.scripts['slate.js'];

    cy.window({ log: false }).then(win => {
      evaluate(win, slate);
      win.__cuelineSlate!.show(SLATE_COLOUR);
      return win.__cuelineSlate!.painted();
    });
    cy.wait(this.options.slateHoldMs ?? SLATE_HOLD_MS, { log: false });
    cy.window({ log: false }).then(win => {
      win.__cuelineSlate!.hide();
      return win.__cuelineSlate!.painted();
    });
    cy.then(() => {
      this.slateEndedAtMs = this.now();
    });
    cy.wait(SLATE_SETTLE_MS, { log: false });
  }

  private offCamera(step: Step): void {
    const from = this.now();
    const tempo = this.tempo;

    // Played at setting-up speed: nobody is going to see it.
    this.tempo = FAST;

    this.offCameraPart(step);

    cy.then(() => {
      this.tempo = tempo;
      this.marks.length = 0;
      this.cuts.push({ fromMs: from, toMs: this.now() });
    });
  }

  /** A part of off-camera work: its own commands, or each part asked whether it runs when it comes up. */
  private offCameraPart(step: Step): void {
    const parts = step.offCameraParts;
    if (!parts) {
      step.action();
      return;
    }
    for (const part of parts) {
      cy.then(() => {
        if (part.runs()) this.offCameraPart(part);
      });
    }
  }

  private playStep(step: Step, n: number): void {
    const start = this.now();

    // A clip is spliced in by the renderer: the recording spends no time on it.
    if (step.kind === 'clip') {
      this.played.push({ n, startMs: start, actionEndMs: start, endMs: this.now(), marks: this.takeMarks() });
      return;
    }

    // An instruction ends with its sentence; a showing starts with it (look.timing). Under auto the
    // wait is queued by the step's first click, if it has one.
    const owed = owedToTheNarrator(step, n, this.narration, this.actions);
    const timing = step.timing ?? this.settings.timing;
    if (timing === 'act-last' && owed > 0) cy.wait(owed, { log: false });

    cy.then(() => {
      this.pointerCueMs = timing === 'auto' ? owed : 0;
      step.action();
      this.pointerCueMs = 0;
    });

    cy.then(() => {
      const acted = this.now();
      let still: PlayedStep['still'];

      if (this.environment.kind === 'frames') {
        cy.wait(step.heldMs + STILL_SETTLE_MS, { log: false });
        this.takeStill(n).then(taken => {
          still = taken;
        });
      }

      cy.then(() => {
        const said = this.narration?.get(n);
        const remaining = said === undefined ? 0 : said - (this.now() - start);
        if (remaining > 0) cy.wait(remaining, { log: false });
        if (step.heldMs > 0 && !still) cy.wait(step.heldMs, { log: false });
        if (this.tempo.pauseAfterStepMs > 0) cy.wait(this.tempo.pauseAfterStepMs, { log: false });

        if (this.audience) cy.window({ log: false }).then(win => win.__cuelineLook?.release());

        cy.then(() => {
          this.played.push({ n, startMs: start, actionEndMs: acted, endMs: this.now(), marks: this.takeMarks(), still });
        });
      });
    });
  }

  private takeStill(n: number): Cypress.Chainable<{ file: string; control?: string }> {
    const shoot = (name: string, to: string, clip?: Box) => {
      let saved = '';
      cy.screenshot(`cueline-${name}`, {
        capture: 'viewport',
        overwrite: true,
        log: false,
        clip: clip ? { x: clip.x, y: clip.y, width: clip.w, height: clip.h } : undefined,
        onAfterScreenshot: (_: unknown, details: { path: string }) => {
          saved = details.path;
        },
      } as Partial<Cypress.ScreenshotOptions>);
      cy.then(() => cy.task('cueline:still', { from: saved, to }, { log: false }));
    };

    const file = stillFileFor(n);
    const crop = controlCrop(this.marks, this.settings.width, this.settings.height);

    shoot(`step-${n}`, file);

    if (!crop) return cy.wrap<{ file: string; control?: string }>({ file }, { log: false });

    const control = controlFileFor(n);
    shoot(`step-${n}-control`, control, crop);
    return cy.wrap<{ file: string; control?: string }>({ file, control }, { log: false });
  }

  private takeMarks(): Box[] {
    return this.marks.splice(0, this.marks.length);
  }

  private finish(): void {
    const kind = this.environment.kind;

    if (kind === 'measure') cy.task('cueline:measured', { steps: this.played }, { log: false });
    if (kind === 'frames') cy.task('cueline:stills', { text: stillsJson(this.played) }, { log: false });
    if (this.filming) {
      cy.task(
        'cueline:recorded',
        { steps: this.played, cuts: this.cuts, closedAtMs: this.now(), slateEndedAtMs: this.slateEndedAtMs },
        { log: false },
      );
    }
  }
}

/**
 * Keeps the page painting on a filmed run. Cypress's video of Electron is made of the frames the page
 * paints, so a page that sits still for a sentence gives it nothing to write and the video's clock
 * falls behind the take's — the guide's pictures then come from the wrong moment. Two pixels in the
 * top left corner change on every frame: far too few to see, enough that every frame is written.
 */
const TICKER = `(function () {
  if (window.__cuelineTicker) return;
  window.__cuelineTicker = true;
  function attach() {
    var dot = document.createElement('div');
    dot.setAttribute('data-cueline-ticker', '');
    dot.style.cssText = 'position:fixed;top:0;left:0;width:2px;height:2px;z-index:2147483647;pointer-events:none;';
    (document.body || document.documentElement).appendChild(dot);
    var odd = false;
    (function frame() {
      if (!dot.isConnected) (document.body || document.documentElement).appendChild(dot);
      odd = !odd;
      dot.style.background = odd ? 'rgba(127,127,127,0.02)' : 'rgba(128,128,128,0.03)';
      requestAnimationFrame(frame);
    })();
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', attach);
  else attach();
})();`;

/** Cypress before 16, which the types (16's) no longer describe: public values come through `env`. */
interface OlderCypress {
  env(name: string): unknown;
}

/** Runs a script in the application's window, before its own: what Playwright's init scripts do. */
function evaluate(win: Window, script: string): void {
  (win as Window & typeof globalThis).eval(script);
}
