/// <reference types="cypress" />
/**
 * The Node half of Cueline for Cypress, called from `setupNodeEvents` in cypress.config.ts. It hands
 * the `CUELINE_*` variables to the specs, sizes the browser to the project's picture, turns on
 * Cypress's own video when the run is filmed, and writes what the specs send it — `steps.json`,
 * `stories.json`, `actions.json`, `stills.json` and, once the spec's video is finished,
 * `timeline.json` beside the video in `record/`.
 *
 * ```ts
 * import { defineConfig } from 'cypress';
 * import { cueline } from '@cueline/e2e/cypress/plugin';
 *
 * export default defineConfig({
 *   e2e: { setupNodeEvents: (on, config) => cueline(on, config) },
 * });
 * ```
 */
import * as fs from 'node:fs';
import * as path from 'node:path';

import { readEnvironment, VARIABLES } from '../core/contract';
import type { JsonValue } from '../core/json';
import type { ConfigScope } from '../core/layers';
import { actionsJson, timelineJson, type Cut, type PlayedStep } from '../core/timeline';
import { addStory, browserScript, fingerprint, prepareOut, readSettings, writeText } from '../node/files';

/** What a spec sends once it has played a filmed story: the timeline, waiting for its video. */
interface Recorded {
  steps: PlayedStep[];
  cuts: Cut[];
  closedAtMs: number;
  slateEndedAtMs: number | undefined;
}

/** What the browser half is told before it plays. */
export interface Prepared {
  settings: ReturnType<typeof readSettings>;
  narration: [number, number][] | undefined;
  actions: [number, number][] | undefined;
  scripts: Record<string, string>;
}

/**
 * Sets Cypress up for Cueline and returns the config to hand back from `setupNodeEvents`. Further
 * `on('after:spec')` handlers of the project's own still run: Cypress keeps one per event, so this one
 * calls `options.afterSpec` when given.
 */
export function cueline(
  on: Cypress.PluginEvents,
  config: Cypress.PluginConfigOptions,
  options: { afterSpec?: (spec: Cypress.Spec, results: CypressCommandLine.RunResult) => void | Promise<void> } = {},
): Cypress.PluginConfigOptions {
  const environment = readEnvironment(n => process.env[n]);
  // The browser is sized once for the whole run, before any story is known: to a story that names no
  // line and sets nothing — the file with its default line, if it has one.
  const settings = readSettings(environment.project);
  const filming = environment.kind === 'record';
  let recorded: Recorded | undefined;

  // To the specs: Cypress.expose on newer Cypress (16), Cypress.env on older ones.
  for (const name of VARIABLES) {
    const value = process.env[name];
    if (value === undefined) continue;
    config.env[name] = value;
    // Absent on an older Cypress.
    if (config.expose) config.expose[name] = value;
  }

  // The picture is the page: the viewport at the project's size, the browser window just as large,
  // and on a filmed run Cypress's own video of it, uncompressed so no frame of the clapperboard is lost.
  if (environment.kind !== 'plain') {
    config.viewportWidth = settings.width;
    config.viewportHeight = settings.height;
  }

  if (filming) {
    config.video = true;
    config.videoCompression = false;
  }

  on('before:browser:launch', (browser, launch) => {
    if (environment.kind === 'plain') return launch;

    // Cypress's video of Edge (and Chrome, the same engine) was seen to be the whole browser window,
    // with the application scaled to fit it and bars beside it: neither the project's size nor the
    // application alone. Electron, Cypress's default browser, gives the application at its own size.
    // Other browsers are refused with them rather than trusted untried.
    if (filming && browser.name !== 'electron')
      throw new Error(
        `cueline: a film is recorded in Cypress's default browser, Electron; ${browser.name} records a scaled picture. Leave --browser out of "test.command" in cueline.json.`,
      );

    if (browser.family === 'chromium' && browser.name !== 'electron') {
      launch.args.push(`--window-size=${settings.width},${settings.height}`, '--force-device-scale-factor=1');
    } else if (browser.name === 'electron') {
      launch.preferences.width = settings.width;
      launch.preferences.height = settings.height;
    }

    return launch;
  });

  on('task', {
    'cueline:write'({ folder, name, text }: { folder: string; name: string; text: string }) {
      writeText(folder, name, text);
      return null;
    },

    async 'cueline:story'({ out, entry }: { out: string; entry: Record<string, JsonValue> }) {
      await addStory(out, entry);
      return null;
    },

    'cueline:prepare'(scope: ConfigScope | null): Prepared {
      const kind = environment.kind;
      const story = readSettings(environment.project, scope ?? {});

      // Cypress opens its browser once per run, at the size above; a story recorded at another would
      // be scaled into the wrong picture.
      if (kind !== 'plain' && (story.width !== settings.width || story.height !== settings.height))
        throw new Error(
          `cueline: this story is recorded at ${story.width}×${story.height} (its line or its settings change "capture"), ` +
            `and Cypress sizes its browser once for the whole run, at ${settings.width}×${settings.height}. ` +
            'Set "capture" in cueline.json for every story, or record this one with Playwright Test.',
        );

      const { narration, actions } = prepareOut(environment);

      return {
        settings: story,
        narration: narration ? [...narration] : undefined,
        actions: actions ? [...actions] : undefined,
        scripts: Object.fromEntries(
          (['cursor.js', 'look.js', 'slate.js', 'filming.js'] as const).map(name => [name, browserScript(name)]),
        ),
      };
    },

    'cueline:measured'({ steps }: { steps: PlayedStep[] }) {
      const work = environment.work!;
      writeText(work, 'actions.json', actionsJson(steps, fingerprint(work)));
      return null;
    },

    'cueline:recorded'(timeline: Recorded) {
      recorded = timeline;
      return null;
    },

    'cueline:still'({ from, to }: { from: string; to: string }) {
      const target = path.join(environment.out!, to);
      fs.mkdirSync(path.dirname(target), { recursive: true });
      fs.renameSync(from, target);
      return null;
    },

    'cueline:stills'({ text }: { text: string }) {
      writeText(environment.out!, 'stills.json', text);
      return null;
    },
  });

  on('after:spec', async (spec, results) => {
    if (filming && recorded) {
      const video = results?.video;

      if (!video || !fs.existsSync(video))
        throw new Error('cueline: Cypress recorded no video of the story; a filmed run needs `video: true` and a browser Cypress can record.');

      const record = path.join(environment.out!, 'record');
      const name = 'take-0' + path.extname(video);

      fs.mkdirSync(record, { recursive: true });
      fs.copyFileSync(video, path.join(record, name));

      writeText(
        environment.out!,
        'timeline.json',
        timelineJson(recorded.steps, recorded.cuts, [
          { n: 0, video: name, startedAtMs: 0, closedAtMs: recorded.closedAtMs, slateEndedAtMs: recorded.slateEndedAtMs },
        ]),
      );

      recorded = undefined;
    }

    await options.afterSpec?.(spec, results);
  });

  return config;
}
