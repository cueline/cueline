import type { Locator } from '@playwright/test';

import { InsetSource, type Box, type InsetPicture } from '../core/step';
import { pngSize } from '../node/files';

/** An inset photographed during a filmed run: the element with a little of the page round it. */
export const Inset = {
  /** A file — a picture or a video, by extension. */
  file: (file: string) => InsetSource.file(file),
  /** The element `target()` finds, with a box drawn round what `highlight()` finds. */
  element(target: () => Locator, options: { highlight?: () => Locator; padding?: number } = {}): InsetSource {
    return InsetSource.capture(() => photograph(target(), options.highlight?.(), options.padding ?? 16));
  },
};

async function photograph(target: Locator, highlight: Locator | undefined, padding: number): Promise<InsetPicture> {
  const page = target.page();

  await target.scrollIntoViewIfNeeded();

  const box = await target.boundingBox();
  if (!box) throw new Error('cueline: the element an inset photographs has no box on screen.');

  const viewport = page.viewportSize() ?? { width: 1920, height: 1080 };
  const x = Math.max(0, Math.floor(box.x - padding));
  const y = Math.max(0, Math.floor(box.y - padding));
  const w = Math.min(viewport.width, Math.ceil(box.x + box.width + padding)) - x;
  const h = Math.min(viewport.height, Math.ceil(box.y + box.height + padding)) - y;

  if (w <= 0 || h <= 0)
    throw new Error('cueline: the element an inset photographs is not on screen, so there is nothing to photograph.');

  const png = await page.screenshot({ clip: { x, y, width: w, height: h } });
  const size = pngSize(png);
  const density = size.width / w;

  let marked: Box | undefined;
  const lit = highlight ? await highlight.boundingBox() : null;
  if (lit) {
    marked = {
      x: Math.round((lit.x - x) * density),
      y: Math.round((lit.y - y) * density),
      w: Math.round(lit.width * density),
      h: Math.round(lit.height * density),
    };
  }

  return { png, width: size.width, height: size.height, highlight: marked, density };
}
