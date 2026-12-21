/**
 * What a story publishes as when it does not name itself: the .NET SDK's rule for a class name, so
 * `ReadingAnArticle` is `reading-an-article` in either language. A name written as words
 * ("Reading an article") is lower-cased and joined by hyphens; any other name, underscores
 * included, follows the .NET rule exactly.
 */
export function slugFrom(name: string): string {
  if (typeof name !== 'string' || name.trim().length === 0) throw new Error('cueline: a story name cannot be empty.');

  const trimmed = name.trim();

  if (/\s/.test(trimmed)) {
    return trimmed
      .toLowerCase()
      .split(/[^\p{L}\p{N}]+/u)
      .filter(word => word.length > 0)
      .join('-');
  }

  const text = withoutNoise(trimmed);
  let slug = '';

  for (let i = 0; i < text.length; i++) {
    if (i > 0 && startsWord(text, i)) slug += '-';
    slug += text[i].toLowerCase();
  }

  return slug;
}

const NOISE = ['Scenario', 'Story', 'Tests', 'Test'];

function withoutNoise(name: string): string {
  for (const suffix of NOISE) {
    if (name.length > suffix.length && name.endsWith(suffix)) return name.slice(0, -suffix.length);
  }
  return name;
}

const isDigit = (c: string) => /\p{Nd}/u.test(c);
const isUpper = (c: string) => /\p{Lu}/u.test(c);
const isLower = (c: string) => /\p{Ll}/u.test(c);

function startsWord(text: string, i: number): boolean {
  const previous = text[i - 1];
  const current = text[i];

  if (isDigit(current) !== isDigit(previous)) return true;
  if (!isUpper(current)) return false;

  // A capital after anything that is not a capital always opens a word.
  if (!isUpper(previous)) return true;

  // Inside a run of capitals, only the last one opens a word, when a lower-case letter follows it.
  return i + 1 < text.length && isLower(text[i + 1]);
}
