/**
 * Hides what looks like a secret in text that lands in a file: keys, tokens, passwords after their
 * label, e-mail addresses and the account name in a path into someone's home folder. A subset of what
 * .NET's `SecretDetectors` knows, by the same shapes: no IBANs, card numbers, PESEL, NIP or long
 * random-looking strings.
 */

export const HIDDEN = '[hidden]';

const PRIVATE_KEY = /-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?(?:-----END [A-Z ]*PRIVATE KEY-----|$)/g;

// A value after its label: key=value, "key": "value" (also escaped inside a string), --flag value, and a
// label with a prefix such as DB_PASSWORD or access_token.
const LABEL =
  '(?<label>password|passwd|pwd|passphrase|hasło|haslo|(?<![a-z])(?:secret|token|authorization)|(?:access|refresh|client|auth|session|api)[_-]?(?:token|secret)|api[ _-]?key)';
const VALUE =
  '(?<scheme>(?:bearer|basic)\\s+)?(?:\\\\?(?<quote>["\'])(?<quoted>(?:\\\\.|(?!\\k<quote>)[^\\\\\\r\\n]){3,})|(?<bare>[^\\s"\'\\\\][^\\s"\']{2,}))';
const KEYED = new RegExp(`${LABEL}(?:\\\\?["'])?\\s*(?:=>|[:=])\\s*${VALUE}`, 'gi');
const FLAG = new RegExp(`(?<![\\w-])--?[a-z0-9-]*?${LABEL}\\s+(?!-)${VALUE}`, 'gi');

// What Playwright's call log shows was typed: fill("…"), type("…"), pressSequentially("…") and
// insertText("…"), also page.fill(selector, "…"). The last string argument is the value; the call stays.
const TYPED =
  /\b(?<head>(?:fill|type|pressSequentially|insertText)\((?:\s*(?<arg>["'`])(?:\\.|(?!\k<arg>)[^\\\r\n])*\k<arg>\s*,)*\s*(?<quote>["'`]))(?<value>(?:\\.|(?!\k<quote>)[^\\\r\n])+)(?<close>\k<quote>)/g;

const PLACEHOLDER =/^(?:\$\{?[A-Za-z_]\w*\}?|%\w+%|<[^>]*>|\{\{.*|\[hidden\].*)$/;

// Shapes of their own. A group named `value` is the secret; without one the whole match is.
const SHAPES: RegExp[] = [
  /\bsk_(?:live_|test_)?[A-Za-z0-9]{16,}\b|\bsk-(?:ant-[a-z]+\d{2}-[A-Za-z0-9_-]{20,}|or-v1-[0-9a-fA-F]{64}\b|(?:proj|svcacct|admin)-[A-Za-z0-9_-]{20,}|[A-Za-z0-9]{20,}\b)/g,
  /(?<=(?:api[ _-]?key|(?:subscription|speech|access|primary|secondary)[ _-]?key|client[ _-]?secret|secret|token|(?<![A-Za-z_])key(?: ?[12])?)["']?(?:\s*[:=]\s*|\s+)["']?)[0-9a-f]{32}(?![\w-]|\.\w)/gi,
  /(?<=\b[A-Z][A-Z0-9_]*_(?:API_KEY|TOKEN|SECRET)\s*=\s*["']?)(?![$%{<\[])(?=[^\s"']*\d|(?=[^\s"']*[a-z])[^\s"']+[A-Z])[^\s"']{8,}/g,
  /\beyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}/g,
  /(?<=\bbearer\s+)[A-Za-z0-9\-._~+/]{16,}=*/gi,
  /\b(?:AKIA|ASIA|AGPA|AIDA|AROA|ANPA|ANVA|AIPA)[0-9A-Z]{16}\b/g,
  /\b(?:gh[pousr]_[A-Za-z0-9]{36}|github_pat_[A-Za-z0-9_]{22,})\b/g,
  /\bAIza[0-9A-Za-z_-]{35}\b/g,
  /\bxox[abprs]-[A-Za-z0-9-]{10,}/g,
  /\b[A-Za-z0-9_~.-]{3}\dQ~[A-Za-z0-9_~.-]{31,34}/g,
  /(?<=\b(?:AccountKey|SharedAccessKey|sig)=)[A-Za-z0-9+/%]{20,}={0,2}/gi,
  /(?<![A-Za-z0-9+/])[A-Za-z0-9+/]{86}==/g,
];

const EMAIL = /\b[A-Za-z0-9._%+-]+@([A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)*\.[A-Za-z]{2,})\b/g;

// Domains reserved for examples, and file names that only look like addresses (`icon@2x.png`). An ending
// that is also a top-level domain (.md, .zip) is not one of them: people get mail there.
const NOBODY =
  /(?:^|\.)example\.(?:com|org|net)$|\.(?:example|test|invalid|localhost)$|\.(?:png|jpg|jpeg|gif|svg|webp|webm|mp4|mp3|wav|vtt|json|xml|yml|yaml|txt|htm|html|css|js|ts|cs|csproj|dll|exe|pdf|ps1)$/i;

// The account name in C:\Users\<name>, /Users/<name> and /home/<name>, as .NET's UserFolderPattern finds it.
const USER_FOLDER =
  /(?<folder>\b[a-z] ?: ?[\\/|] ?Users ?[\\/|] ?|(?<![\w.\\/|~-])\/(?:home|Users)\/)(?<name>[^\\/|\s"'<>:*?%$]{1,64}?)(?= ?[\\/|]|\s|$|["'>),;])/gi;

// Folders there that belong to no one in particular: a path into one names no person.
const SHARED_PROFILES = new Set(
  ['public', 'default', 'default user', 'all users', 'runner', 'runneradmin', 'vscode', 'node', 'root'],
);

/** `text` with everything that looks like a secret replaced by {@link HIDDEN}. */
export function hideSecrets(text: string): string {
  // Labelled values first and whole, so that no other pattern leaves a part of one behind.
  // What a test typed into a field goes first, whatever it looks like: it has no label in the call log.
  let hidden = text
    .replace(PRIVATE_KEY, HIDDEN)
    .replace(TYPED, `$<head>${HIDDEN}$<close>`)
    .replace(KEYED, hideLabelled)
    .replace(FLAG, hideLabelled);

  for (const shape of SHAPES) hidden = hidden.replace(shape, HIDDEN);

  return hidden
    .replace(EMAIL, (address: string, domain: string) => (NOBODY.test(domain) ? address : HIDDEN))
    .replace(USER_FOLDER, (path: string, folder: string, name: string) =>
      SHARED_PROFILES.has(name.toLowerCase()) ? path : folder + HIDDEN);
}

function hideLabelled(...found: unknown[]): string {
  const match = found[0] as string;
  const groups = found[found.length - 1] as Record<string, string | undefined>;
  const value = groups.quoted ?? groups.bare ?? '';

  // Dots and stars are a field that hides what is in it already.
  if (PLACEHOLDER.test(value) || /^[•●*·∙○.°…]+$/.test(value)) return match;

  const loose =
    groups.bare !== undefined && groups.scheme === undefined && /(?:secret|token)$|^authorization$|^api/i.test(groups.label!);
  if (loose && !/\d/.test(value) && !(/[a-z]/.test(value) && /.[\s\S]*[A-Z]/.test(value))) return match;

  return match.slice(0, match.length - value.length) + HIDDEN;
}
