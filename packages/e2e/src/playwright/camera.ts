import { setTimeout as delay } from 'node:timers/promises';

import type { Locator, Page } from '@playwright/test';

import type { ProjectSettings } from '../core/project';
import type { Box } from '../core/step';
import type { Tempo } from '../core/timeline';

/** What the camera needs to know about the run it films. */
export interface Scene {
  readonly page: Page;
  readonly tempo: Tempo;
  /** Whether anybody will see this run: a film, a measurement at a viewer's pace, the guide's pictures. */
  readonly audience: boolean;
  readonly highlight: ProjectSettings['highlight'];
  readonly scroll: ProjectSettings['scroll'];
  /** The frame the outline highlight draws: `look.outline`. */
  readonly outline: ProjectSettings['outline'];
  /** The boxes the current step touched. */
  readonly marks: Box[];
  /**
   * The wait the current step owes its sentence under `look.timing: auto`, spent before its first
   * click and then zero — so what the step showed first is on screen as the sentence starts, and the
   * click lands as it ends.
   */
  pointerCueMs: number;
}

/**
 * Puts a Playwright locator on camera: the page travels to it, the cursor a viewer sees moves there,
 * it is lit, and its box is written down for the close-up and the guide's picture of the control.
 * On a plain test run it only acts, at test speed, and draws nothing.
 *
 * ```ts
 * Step.do(() => camera.click(page.getByRole('button', { name: 'Save' })))
 * ```
 */
export class Camera {
  constructor(private readonly scene: () => Scene) {}

  /** Points at the element: travels there and lights it, without touching it. */
  async pointAt(locator: Locator): Promise<void> {
    await this.frame(locator);
  }

  /** Clicks the element, with the cursor travelling there and pressing first. */
  async click(locator: Locator): Promise<void> {
    const scene = this.scene();
    const owed = scene.pointerCueMs;
    if (owed > 0) {
      scene.pointerCueMs = 0;
      await delay(owed);
    }
    const centre = await this.frame(locator);

    if (!scene.audience) {
      await locator.click();
      return;
    }

    // Asked whether it would take the click before the cursor visibly presses on it.
    await locator.click({ trial: true });
    await press(scene.page, true);
    await scene.page.mouse.click(centre.x, centre.y);
    await press(scene.page, false);
  }

  /** Clicks into the field, clears it and types, key by key at the tempo's pace. */
  async type(locator: Locator, text: string): Promise<void> {
    await this.click(locator);
    await locator.clear();
    await locator.pressSequentially(text, { delay: this.scene().tempo.typingDelayMs });
  }

  /** Presses a key in the element, after pointing at it. */
  async press(locator: Locator, key: string): Promise<void> {
    await this.frame(locator);
    await locator.press(key);
  }

  /** Chooses an option of a select, after pointing at it. */
  async select(locator: Locator, value: string | string[]): Promise<void> {
    await this.frame(locator);
    await locator.selectOption(value);
  }

  /** Brings the element into view, travels the cursor there, lights it and notes its box. Returns its centre. */
  private async frame(locator: Locator): Promise<{ x: number; y: number }> {
    const scene = this.scene();

    await locator.waitFor({ state: 'visible' });

    if (scene.audience) {
      await draw(() =>
        locator.evaluate(
          (el, [ms, mode]) => window.__cuelineLook?.scrollTo(el, ms, mode),
          [scene.tempo.scrollMs, scene.scroll] as const,
        ),
      );
    }

    await locator.scrollIntoViewIfNeeded();

    const box = await locator.boundingBox();

    if (!box)
      throw new Error(
        'cueline: this element is visible but has no box on screen, so there is nowhere to send the cursor. An element with no size usually means the locator matched a wrapper rather than the thing inside it.',
      );

    scene.marks.push({ x: Math.round(box.x), y: Math.round(box.y), w: Math.round(box.width), h: Math.round(box.height) });

    const centre = { x: box.x + box.width / 2, y: box.y + box.height / 2 };

    if (scene.audience) {
      await draw(() =>
        locator.evaluate(
          (el, [style, outline]) => window.__cuelineLook?.light(el, style, outline),
          [scene.highlight, scene.outline] as const,
        ),
      );
      await Promise.all([
        draw(() =>
          scene.page.evaluate(
            ([x, y, ms]) => window.__cuelineCursor?.moveTo(x, y, ms),
            [centre.x, centre.y, scene.tempo.cursorTravelMs] as const,
          ),
        ),
        scene.page.mouse.move(centre.x, centre.y, { steps: scene.tempo.cursorTravelMs > 0 ? 12 : 1 }),
      ]);
    }

    return centre;
  }
}

async function press(page: Page, down: boolean): Promise<void> {
  await draw(() => page.evaluate(d => (d ? window.__cuelineCursor?.press() : window.__cuelineCursor?.release()), down));
}

/**
 * Draws on the page, and lets a page that is being left go: the next document gets every script from
 * the init scripts anyway.
 */
export async function draw(work: () => Promise<unknown>): Promise<boolean> {
  try {
    await work();
    return true;
  } catch (error) {
    if (error instanceof Error && /Execution context was destroyed|navigation/i.test(error.message)) return false;
    throw error;
  }
}
