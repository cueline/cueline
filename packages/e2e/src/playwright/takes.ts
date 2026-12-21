import * as path from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';

import type { Browser, BrowserContext, BrowserContextOptions, Page, TestInfo } from '@playwright/test';

import type { RunMode } from '../core/contract';
import type { ProjectSettings } from '../core/project';
import { SLATE_COLOUR, SLATE_HOLD_MS, SLATE_SETTLE_MS, type Take } from '../core/timeline';
import { browserScript } from '../node/files';
import type { Redactor } from './redactor';

/** What a take is opened with: the story's own browser options, over the project's. */
export interface TakeOptions {
  url?: string | ((language: string) => string);
  contextOptions?: BrowserContextOptions | ((language: string) => BrowserContextOptions);
  slateHoldMs?: number;
}

/**
 * The takes of one run: each a browser context of its own with its own video, opened at the project's
 * size with Cueline's scripts in it and, when filmed, a clapperboard before its first step.
 */
export class Takes {
  readonly done: Take[] = [];
  private current: { context: BrowserContext; page: Page } | undefined;
  private startedAtMs = 0;
  private slateEndedAtMs: number | undefined;

  constructor(
    private readonly browser: Browser,
    private readonly testInfo: TestInfo,
    private readonly settings: ProjectSettings,
    private readonly options: TakeOptions,
    private readonly language: string,
    private readonly mode: RunMode,
    /** Where the videos go: `record/` in the run's folder. */
    private readonly record: string,
    private readonly redactor: Redactor | undefined,
    private readonly now: () => number,
  ) {}

  /** The page of the open take, if one is open. */
  get page(): Page | undefined {
    return this.current?.page;
  }

  /** The open take; reached before there is one only when the page is touched outside a step's action. */
  get open(): { context: BrowserContext; page: Page } {
    if (!this.current)
      throw new Error(
        'cueline: there is no browser yet. This is reached while the story is being read, which usually means the page was touched outside a step\'s action.',
      );
    return this.current;
  }

  async openTake(): Promise<void> {
    const { width, height } = this.settings;
    const asked = typeof this.options.contextOptions === 'function'
      ? this.options.contextOptions(this.language)
      : this.options.contextOptions;

    const context = await this.browser.newContext({
      ...configured(this.testInfo),
      ...asked,
      viewport: { width, height },
      // Recording captures the viewport, so the two agree; left to differ, the picture is scaled and goes soft.
      recordVideo: this.mode.filming ? { dir: this.record, size: { width, height } } : undefined,
    });

    // A take after the first starts once its context is open, as in the .NET SDK.
    if (this.done.length > 0) this.startedAtMs = this.now();

    if (this.mode.filming) await context.addInitScript({ content: browserScript('filming.js') });
    if (this.mode.audience) {
      await context.addInitScript({ content: browserScript('cursor.js') });
      await context.addInitScript({ content: browserScript('look.js') });
    }

    const page = await context.newPage();
    this.current = { context, page };

    // Before the application is opened, so what is covered is covered from its first frame.
    await this.redactor?.open(page);

    const url = typeof this.options.url === 'function' ? this.options.url(this.language) : this.options.url ?? this.settings.url;
    if (url) await page.goto(url);

    if (this.mode.filming) await this.clap(page);
  }

  async closeTake(): Promise<void> {
    if (!this.current) return;

    const { context, page } = this.current;
    const video = page.video();

    await this.redactor?.stop();
    await context.close();

    this.done.push({
      n: this.done.length,
      video: video ? path.basename(await video.path()) : undefined,
      startedAtMs: this.startedAtMs,
      closedAtMs: this.now(),
      slateEndedAtMs: this.slateEndedAtMs,
    });

    this.slateEndedAtMs = undefined;
    this.current = undefined;
  }

  async newTake(): Promise<void> {
    await this.closeTake();
    await this.openTake();
  }

  /** The clapperboard: a full-viewport #ff00ff card, held up and taken down; when it came down is noted. */
  private async clap(page: Page): Promise<void> {
    const slate = browserScript('slate.js');

    await page.context().addInitScript({ content: slate });
    await page.evaluate(slate);
    await page.evaluate(colour => window.__cuelineSlate!.show(colour), SLATE_COLOUR);
    await page.evaluate(() => window.__cuelineSlate!.painted());
    await delay(this.options.slateHoldMs ?? SLATE_HOLD_MS);
    await page.evaluate(() => window.__cuelineSlate!.hide());
    await page.evaluate(() => window.__cuelineSlate!.painted());

    this.slateEndedAtMs = this.now();

    await delay(SLATE_SETTLE_MS);
  }
}

/** The context options the project's playwright.config sets under `use`, that a context of Cueline's keeps. */
function configured(testInfo: TestInfo): BrowserContextOptions {
  const use = (testInfo.project.use ?? {}) as Record<string, unknown>;
  const kept = [
    'acceptDownloads', 'baseURL', 'bypassCSP', 'colorScheme', 'deviceScaleFactor', 'extraHTTPHeaders', 'geolocation',
    'hasTouch', 'httpCredentials', 'ignoreHTTPSErrors', 'isMobile', 'javaScriptEnabled', 'locale', 'offline',
    'permissions', 'proxy', 'reducedMotion', 'serviceWorkers', 'storageState', 'timezoneId', 'userAgent',
  ];
  const options: Record<string, unknown> = {};
  for (const key of kept) if (use[key] !== undefined) options[key] = use[key];
  return options as BrowserContextOptions;
}
