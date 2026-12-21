/**
 * A language code as BCP 47 writes it, by the .NET SDK's LanguageCode rule: any case is taken, and `_`
 * joins subtags like `-`. The canonical form is what is stored and compared: `en`, `pt-BR`,
 * `zh-Hant-TW`, `es-419` — the language in lower case, a two-letter region in upper case, a
 * four-letter script in title case, everything else (and everything after a one-character subtag)
 * in lower case. Returns undefined when it is not a language code: two or three letters, then
 * subtags of one to eight letters or digits.
 */
export function canonicalLanguage(code: unknown): string | undefined {
  if (typeof code !== 'string' || code.length === 0) return undefined;

  const subtags = code.split(/[-_]/);

  if (!/^[A-Za-z]{2,3}$/.test(subtags[0])) return undefined;

  const written: string[] = [];
  let extension = false;

  for (let i = 0; i < subtags.length; i++) {
    const subtag = subtags[i];

    if (!/^[A-Za-z0-9]{1,8}$/.test(subtag)) return undefined;

    extension ||= i > 0 && subtag.length === 1;
    written.push(cased(subtag, i === 0 || extension));
  }

  return written.join('-');
}

function cased(subtag: string, lower: boolean): string {
  if (lower || !/^[A-Za-z]+$/.test(subtag)) return subtag.toLowerCase();
  if (subtag.length === 2) return subtag.toUpperCase();
  if (subtag.length === 4) return subtag[0].toUpperCase() + subtag.slice(1).toLowerCase();
  return subtag.toLowerCase();
}
