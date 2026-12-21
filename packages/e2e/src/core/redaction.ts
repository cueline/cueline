/**
 * Something on screen that must not reach the film: an e-mail address, a token, a customer's name.
 * The .NET SDK's `Redaction`, with the same kinds, presets and refusals. Covered in the page itself
 * (the .NET package's own `redact.js`) before anything is recorded, so the film, the guide's pictures
 * and every inset show the cover and none of them ever held what was under it.
 *
 * ```ts
 * Step.do(() => profile.open())
 *   .cue('en', 'Your profile shows the address we write to.')
 *   .redact(() => page.getByTestId('email'))      // an element a locator finds
 *   .redact(Redaction.selector('[data-secret]'))  // anything matching a CSS selector
 *   .redact(Redaction.text('email')),             // any text that looks like an e-mail address
 * ```
 *
 * Deterministic, never guessed: what is covered is what the story and `look.redact` name. A step's
 * redaction holds from that step to the end of the story, across new takes.
 */

/** What a {@link Redaction} covers. The .NET SDK's `AutomationId` is a desktop control's and has no place here. */
export type RedactionKind = 'element' | 'selector' | 'text' | 'area';

/** A fixed rectangle to cover, in the page's viewport pixels. */
export interface RedactArea {
  x: number;
  y: number;
  width: number;
  height: number;
}

/**
 * The patterns a project can name instead of writing them — the .NET SDK's `RedactLook.Presets`,
 * character for character. Each is a regular expression JavaScript and .NET read alike.
 */
export const REDACT_PRESETS: Readonly<Record<string, string>> = Object.freeze({
  email: '[A-Za-z0-9._%+\\-]+@[A-Za-z0-9.\\-]+\\.[A-Za-z]{2,}',
  // A JSON Web Token, or any unbroken run of 32 or more key-like characters: API keys, session ids.
  token: 'eyJ[A-Za-z0-9_\\-]+\\.[A-Za-z0-9_\\-]+\\.[A-Za-z0-9_\\-]+|[A-Za-z0-9_\\-]{32,}',
  iban: '\\b[A-Z]{2}[0-9]{2}(?: ?[A-Z0-9]{4}){2,7}(?: ?[A-Z0-9]{1,4})?\\b',
  card: '\\b(?:[0-9][ \\-]?){12,18}[0-9]\\b',
});

/** A pattern as the page uses it: a preset's expression, or the pattern itself. */
export function redactExpression(pattern: string): string {
  const name = pattern.trim();
  return Object.hasOwn(REDACT_PRESETS, name) ? REDACT_PRESETS[name] : pattern;
}

/**
 * Refuses a pattern that is no regular expression when the story is read or the project loaded — not
 * halfway through a recording, where the page would quietly cover nothing.
 */
export function checkRedactPattern(pattern: unknown, where: string): void {
  const presets = Object.keys(REDACT_PRESETS).join(', ');

  if (typeof pattern !== 'string' || pattern.trim().length === 0)
    throw new Error(`${where}: a pattern is empty. Name a preset (${presets}) or write a regular expression.`);

  try {
    new RegExp(redactExpression(pattern), 'g');
  } catch (error) {
    throw new Error(
      `${where}: "${pattern}" is neither a preset (${presets}) nor a regular expression: ${(error as Error).message}`,
    );
  }
}

export class Redaction {
  private constructor(
    readonly kind: RedactionKind,
    readonly value: string | undefined,
    readonly area: RedactArea | undefined,
    readonly find: (() => unknown) | undefined,
  ) {}

  /** Every element matching a CSS selector — covered in the same frame the page paints it. */
  static selector(css: string): Redaction {
    if (typeof css !== 'string' || css.trim().length === 0)
      throw new Error('cueline: a redaction needs a selector to cover, such as "[data-secret]".');
    return new Redaction('selector', css.trim(), undefined, undefined);
  }

  /**
   * Every piece of text on the page that matches a pattern, and every field whose value does: a
   * preset (`email`, `token`, `iban`, `card`) or a regular expression.
   */
  static text(pattern: string): Redaction {
    if (typeof pattern !== 'string' || pattern.trim().length === 0)
      throw new Error('cueline: a redaction needs a pattern, such as "email" or "token".');
    checkRedactPattern(pattern, 'cueline: Redaction.text');
    return new Redaction('text', pattern.trim(), undefined, undefined);
  }

  /** A fixed rectangle in the viewport, from its top-left corner — for what nothing can find, such as a canvas. */
  static rectangle(x: number, y: number, width: number, height: number): Redaction {
    for (const [name, value] of [['x', x], ['y', y], ['width', width], ['height', height]] as const) {
      if (!Number.isInteger(value)) throw new RangeError(`cueline: a redaction's ${name} is a whole number of pixels.`);
    }
    if (width <= 0 || height <= 0) throw new RangeError('cueline: a redaction\'s rectangle has to be wider and taller than nothing.');
    return new Redaction('area', undefined, { x, y, width, height }, undefined);
  }

  /**
   * An element the runner finds — what `.redact(() => locator)` makes. Never called while the story is
   * read; asked again and again while it plays, so an element drawn anew is covered anew.
   */
  static element(find: () => unknown): Redaction {
    if (typeof find !== 'function')
      throw new TypeError('cueline: a redacted element is handed over as a function that finds it, such as () => page.getByTestId(\'email\').');
    return new Redaction('element', undefined, undefined, find);
  }
}
