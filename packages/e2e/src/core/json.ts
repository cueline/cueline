/**
 * The contract's JSON, written the way the .NET SDK writes it (System.Text.Json, indented, relaxed
 * escaping), so that `steps.json` from TypeScript is the same file, byte for byte.
 *
 * - two-space indentation, `"key": value`, `\n` only, no trailing newline;
 * - properties in the order they were added; `undefined` is left out, and `null` written only where
 *   the contract says a value is switched off (a story's settings);
 * - non-ASCII letters as they are, and escaped exactly where .NET escapes them: control characters,
 *   spaces other than U+0020, line and paragraph separators, private use, unassigned code points,
 *   U+FEFF and everything beyond U+FFFF (as a surrogate pair, upper-case hex);
 * - numbers in .NET's shortest round-trip form: `1E-05`, `1.5E+21`.
 */

export type JsonValue =
  | string
  | number
  | boolean
  | null
  | undefined
  | readonly JsonValue[]
  | { readonly [key: string]: JsonValue };

/** The contract's JSON text of a value. */
export function toJson(value: JsonValue): string {
  return write(value, '');
}

function write(value: JsonValue, indent: string): string {
  if (typeof value === 'string') return quote(value);
  if (typeof value === 'number') return number(value);
  if (typeof value === 'boolean') return value ? 'true' : 'false';

  if (Array.isArray(value)) {
    const items = value as readonly JsonValue[];
    if (items.length === 0) return '[]';
    const inner = indent + '  ';
    return '[\n' + items.map(item => inner + write(item, inner)).join(',\n') + '\n' + indent + ']';
  }

  if (value === null) return 'null';

  if (value === undefined) {
    throw new Error('cueline: a value with nothing to say is left out of a contract file.');
  }

  const entries = Object.entries(value as { [key: string]: JsonValue }).filter(([, v]) => v !== undefined);
  if (entries.length === 0) return '{}';
  const inner = indent + '  ';
  return '{\n' + entries.map(([k, v]) => inner + quote(k) + ': ' + write(v, inner)).join(',\n') + '\n' + indent + '}';
}

const SHORT: Record<number, string> = { 0x08: '\\b', 0x09: '\\t', 0x0a: '\\n', 0x0c: '\\f', 0x0d: '\\r', 0x22: '\\"', 0x5c: '\\\\' };

// What .NET's relaxed encoder still escapes besides the controls: other spaces, separators, private
// use, unassigned code points and lone surrogates.
const ESCAPED = /[\p{Zs}\p{Zl}\p{Zp}\p{Co}\p{Cn}\p{Cs}]/u;

function quote(text: string): string {
  let out = '"';

  for (const ch of text) {
    const code = ch.codePointAt(0)!;
    const short = SHORT[code];

    if (short !== undefined) out += short;
    else if (code > 0xffff) out += hex(ch.charCodeAt(0)) + hex(ch.charCodeAt(1));
    else if (code < 0x20 || (code >= 0x7f && code <= 0x9f) || code === 0xfeff || (code !== 0x20 && ESCAPED.test(ch)))
      out += hex(code);
    else out += ch;
  }

  return out + '"';
}

function hex(code: number): string {
  return '\\u' + code.toString(16).toUpperCase().padStart(4, '0');
}

function number(value: number): string {
  if (!Number.isFinite(value)) throw new Error(`cueline: ${value} cannot be written to a contract file.`);
  if (Number.isInteger(value) && Math.abs(value) < 1e15) return String(value);

  // The shortest digits that read back as the same number — what both runtimes start from.
  const [mantissa, exponentText] = value.toExponential().split('e');
  const exponent = Number(exponentText);
  const negative = mantissa.startsWith('-');
  const digits = mantissa.replace('-', '').replace('.', '');

  let text: string;

  if (exponent < -4 || exponent >= 17) {
    // .NET: d.dddE+XX, at least two digits of exponent.
    const head = digits[0] + (digits.length > 1 ? '.' + digits.slice(1) : '');
    const sign = exponent < 0 ? '-' : '+';
    text = head + 'E' + sign + String(Math.abs(exponent)).padStart(2, '0');
  } else if (exponent < 0) {
    text = '0.' + '0'.repeat(-exponent - 1) + digits;
  } else if (digits.length <= exponent + 1) {
    text = digits + '0'.repeat(exponent + 1 - digits.length);
  } else {
    text = digits.slice(0, exponent + 1) + '.' + digits.slice(exponent + 1);
  }

  return (negative ? '-' : '') + text;
}
