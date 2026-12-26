/**
 * Covers data in the page before it is recorded — the .NET SDK's `Redactor`, on the same `redact.js`:
 * the page lays a block, or a blur, over every element, field and piece of text it is told about and
 * measures them again before every paint, so the screencast, a still for the guide and an inset all
 * see the cover, and none of them ever held what was under it.
 *
 * Selectors, patterns and rectangles are the page's own business and are covered in the frame they
 * first appear in. An element a story finds with a locator is found by Playwright, not by the page, so
 * it is looked for again every {@link POLL_MS} while the story plays, at the start of every step and
 * before every picture; the page keeps covering it until the element itself goes away.
 */
import { setTimeout as delay } from 'node:timers/promises';

import type { Locator, Page } from '@playwright/test';

import type { RedactLook } from '../core/project';
import { redactExpression, type Redaction } from '../core/redaction';
import { browserScript } from '../node/files';
import { draw } from './camera';

/** How often an element found by a locator is looked for again while the story plays. */
export const POLL_MS = 40;

const BINDING = '__cuelineRedacted';

/** How `redact.js` names, among the covered places, a frame it covered whole. */
const FRAME = 'frame:';

/**
 * The warning for every frame `redact.js` covered whole: one sandboxed without scripts, where nothing
 * inside can be covered. The same words as the .NET SDK's.
 */
export function frameWarnings(places: Iterable<string>): string[] {
  return [...places]
    .filter(p => p.startsWith(FRAME))
    .sort()
    .map(p =>
      `the frame ${p.slice(FRAME.length)} is sandboxed without "allow-scripts", so nothing inside it could be covered: it was covered whole. Check the film before publishing it.`,
    );
}

/** What `__cuelineRedact.configure` is told: the .NET SDK's settings, camel-cased as it sends them. */
interface Settings {
  style: string;
  color: string;
  selectors: string[];
  patterns: string[];
  areas?: { x: number; y: number; width: number; height: number }[];
}

export class Redactor {
  private readonly elements: (() => unknown)[] = [];
  private readonly scripts: Settings[] = [];
  private readonly places = new Set<string>();
  private readonly unread: { selector: string; from: string }[] = [];

  private page: Page | undefined;
  private injected = false;
  private polling = false;
  private poll: Promise<void> | undefined;
  private finding: Promise<unknown> = Promise.resolve();

  constructor(private readonly look: RedactLook) {}

  /**
   * How many distinct places were covered, or undefined when nothing was ever asked to be. Counted
   * across navigations and takes.
   */
  get coveredPlaces(): number | undefined {
    return this.injected ? this.places.size : undefined;
  }

  /** The selectors the page could not read, which therefore cover nothing, each with where it was named. */
  get unreadSelectors(): readonly { selector: string; from: string }[] {
    return this.unread;
  }

  /** What the render report has to warn about the covering: every frame covered whole. */
  get warnings(): string[] {
    return frameWarnings(this.places);
  }

  /**
   * Takes a take's page, before the application is opened: on the first, covers what the project
   * covers in every film from the first frame; on a later one, everything covered on the last take.
   */
  async open(page: Page): Promise<void> {
    if (!this.page) {
      this.page = page;
      if (this.look.selectors.length > 0 || this.look.patterns.length > 0)
        await this.addScript({
          style: this.look.style,
          color: this.look.color,
          selectors: this.look.selectors,
          patterns: this.look.patterns.map(redactExpression),
        }, 'look.redact.selectors in cueline.json');
      return;
    }

    await this.stop();
    this.page = page;

    if (!this.injected) return;

    // A new take is a new context with nothing injected.
    this.injected = false;
    const again = this.scripts.splice(0, this.scripts.length);
    for (const settings of again) await this.addScript(settings);

    if (this.elements.length > 0) this.startPolling();
  }

  /** Covers more, from now to the end of the story. */
  async add(redactions: readonly Redaction[], from = 'a step'): Promise<void> {
    const selectors: string[] = [];
    const patterns: string[] = [];
    const areas: { x: number; y: number; width: number; height: number }[] = [];
    const found: (() => unknown)[] = [];

    for (const redaction of redactions) {
      if (redaction.kind === 'element') found.push(redaction.find!);
      else if (redaction.kind === 'selector') selectors.push(redaction.value!);
      else if (redaction.kind === 'text') patterns.push(redactExpression(redaction.value!));
      else areas.push({ ...redaction.area! });
    }

    await this.addScript({ style: this.look.style, color: this.look.color, selectors, patterns, areas }, from);

    // Under the same turn the poll reads them by.
    await this.exclusive(async () => {
      this.elements.push(...found);
    });

    if (this.elements.length > 0) this.startPolling();

    await this.refresh();
  }

  /**
   * Finds every element a locator names again and brings every cover up to date at once — before a
   * picture, so an element drawn a moment ago is covered in it.
   */
  async refresh(): Promise<void> {
    if (!this.injected) return;

    await this.tag(false);
    await draw(() => this.currentPage.evaluate(() => window.__cuelineRedact?.update()));
  }

  /** Stops looking for elements, before the page is closed: a new take, or the end of the run. */
  async stop(): Promise<void> {
    if (!this.polling) return;

    this.polling = false;
    await this.poll;
    this.poll = undefined;
  }

  private get currentPage(): Page {
    if (!this.page) throw new Error('cueline: covering data needs a page, and there is none yet.');
    return this.page;
  }

  /** `from` names who asked, for a selector the page cannot read; left out when it was warned about already. */
  private async addScript(settings: Settings, from?: string): Promise<void> {
    await this.ensure();

    this.scripts.push(settings);

    const page = this.currentPage;
    const script = `window.__cuelineRedact && window.__cuelineRedact.configure(${JSON.stringify(settings)});`;

    // On the context, so a tab the application opens is covered too.
    await page.context().addInitScript({ content: script });

    const selectors = JSON.stringify(from === undefined ? [] : settings.selectors);
    let refused: string[] = [];
    let unread: string[] = [];
    await draw(async () => {
      [refused, unread] = await page.evaluate<[string[], string[]]>(
        `(() => { ${script} const r = window.__cuelineRedact; return r ? [r.refused(), r.unread(${selectors})] : [[], []]; })()`,
      );
    });

    // The frames already on the page: the init script reaches only documents loaded from now on.
    await this.inFrames(script);

    for (const selector of unread) {
      if (!this.unread.some(u => u.selector === selector && u.from === from)) this.unread.push({ selector, from: from! });
    }

    // Checked when the story was read; a page that still cannot read one would cover nothing, without a word.
    if (refused.length > 0)
      throw new Error(
        `cueline: the page cannot read the redaction pattern(s) ${refused.map(r => `"${r}"`).join(', ')}. Write them as JavaScript regular expressions.`,
      );
  }

  private async ensure(): Promise<void> {
    if (this.injected) return;

    this.injected = true;

    const page = this.currentPage;

    // The count comes back through a binding rather than being read at the end, because a page that
    // navigates takes its own count with it.
    await page.context().exposeFunction(BINDING, (key: string) => {
      this.places.add(key);
    });

    const script = browserScript('redact.js');
    await page.context().addInitScript({ content: script });
    await draw(() => page.evaluate(script));
    await this.inFrames(script);
  }

  /** Runs a script in every frame of the page but the main one. */
  private async inFrames(script: string): Promise<void> {
    const page = this.currentPage;

    for (const frame of page.frames()) {
      if (frame === page.mainFrame()) continue;

      try {
        await draw(() => frame.evaluate(script));
      } catch (error) {
        // Gone from the page, with whatever it showed.
        if (!frame.isDetached()) throw error;
      }
    }
  }

  private startPolling(): void {
    if (this.polling) return;

    this.polling = true;
    this.poll = (async () => {
      while (this.polling) {
        await delay(POLL_MS);
        if (!this.polling) break;

        try {
          await this.tag(true);
        } catch {
          // One pass that failed is tried again at the next; the poll must outlive it.
        }
      }
    })();
  }

  /**
   * Asks Playwright for every element the story named and tags it for the page to cover. Quiet while
   * polling: a page halfway through a navigation is tried again in a moment. Before a picture it is
   * not — a cover that could not be put in place there is a picture that shows what it was meant to hide.
   */
  private tag(quiet: boolean): Promise<void> {
    return this.exclusive(async () => {
      const page = this.page;
      if (this.elements.length === 0 || !page || page.isClosed()) return;

      for (const find of this.elements) {
        try {
          const locator = find();
          if (!isLocator(locator))
            throw new Error('cueline: a redaction in a Playwright story has to find a Locator. Use .redact(() => locator).');

          await draw(() => locator.evaluateAll(els => window.__cuelineRedact?.tag(els) ?? 0));
        } catch (error) {
          if (!quiet) throw error;
        }
      }
    });
  }

  /** One at a time: the poll and a refresh before a picture never tag at once. */
  private exclusive<T>(work: () => Promise<T>): Promise<T> {
    const turn = this.finding.then(work, work);
    this.finding = turn.catch(() => undefined);
    return turn;
  }
}

function isLocator(value: unknown): value is Locator {
  return typeof value === 'object' && value !== null && typeof (value as Locator).evaluateAll === 'function';
}
