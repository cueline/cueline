using System.Text.RegularExpressions;

namespace Cueline.Render.Scan;

internal static partial class SecretDetectors
{
    [GeneratedRegex(@"(?i)(?:\b[a-z] ?: ?[\\/|] ?Users ?[\\/|] ?|(?<![\w.\\/|~-])/(?:home|Users)/)(?<name>[^\\/|\s""'<>:*?%$]{1,64}?)(?= ?[\\/|]|\s|$|[""'>),;])")]
    private static partial Regex UserFolderPattern();

    [GeneratedRegex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----")]
    private static partial Regex PrivateKeyPattern();

    [GeneratedRegex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?(?:-----END [A-Z ]*PRIVATE KEY-----|\z)")]
    private static partial Regex PrivateKeyBlock();

    [GeneratedRegex(@"-----END [A-Z ]*PRIVATE KEY-----")]
    private static partial Regex PrivateKeyEnd();

    // Stripe (sk_live_…), Anthropic (sk-ant-api03-…), OpenRouter (sk-or-v1-<64 hex>) and OpenAI (sk-proj-…,
    // sk-svcacct-…, sk-admin-…, or sk- and a bare run). Twenty characters at least after the prefix, so that
    // a name such as sk-learn is no key.
    [GeneratedRegex(@"\bsk_(?:live_|test_)?[A-Za-z0-9]{16,}\b|\bsk-(?:ant-[a-z]+\d{2}-[A-Za-z0-9_-]{20,}|or-v1-[0-9a-fA-F]{64}\b|(?:proj|svcacct|admin)-[A-Za-z0-9_-]{20,}|[A-Za-z0-9]{20,}\b)")]
    private static partial Regex SkKeyPattern();

    // What Playwright's call log shows was typed: fill("…"), type("…"), pressSequentially("…") and
    // insertText("…"), also page.fill(selector, "…"). The last string argument is the value; the call stays.
    [GeneratedRegex(@"\b(?<head>(?:fill|type|pressSequentially|insertText)\((?:\s*(?<arg>[""'`])(?:\\.|(?!\k<arg>)[^\\\r\n])*\k<arg>\s*,)*\s*(?<quote>[""'`]))(?<value>(?:\\.|(?!\k<quote>)[^\\\r\n])+)(?<close>\k<quote>)")]
    private static partial Regex TypedValuePattern();

    // 32 hex characters only after a label that says it is a key: alone they are as likely a hash, and a
    // GUID has dashes, a git SHA 40 characters and a hashed file name an extension.
    [GeneratedRegex(@"(?i)(?:api[ _-]?key|(?:subscription|speech|access|primary|secondary)[ _-]?key|client[ _-]?secret|secret|token|(?<![A-Za-z_])key(?: ?[12])?)[""']?(?:\s*[:=]\s*|\s+)[""']?(?<value>[0-9a-f]{32})(?![\w-]|\.\w)")]
    private static partial Regex LabelledHexPattern();

    [GeneratedRegex(@"\b[A-Z][A-Z0-9_]*_(?:API_KEY|TOKEN|SECRET)\s*=\s*[""']?(?<value>[^\s""']{8,})")]
    private static partial Regex AssignedPattern();

    [GeneratedRegex(@"\beyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}")]
    private static partial Regex JwtPattern();

    [GeneratedRegex(@"(?i)\bbearer\s+(?<token>[A-Za-z0-9\-._~+/]{16,}=*)")]
    private static partial Regex BearerPattern();

    [GeneratedRegex(@"\b(?:AKIA|ASIA|AGPA|AIDA|AROA|ANPA|ANVA|AIPA)[0-9A-Z]{16}\b")]
    private static partial Regex AwsPattern();

    [GeneratedRegex(@"\b(?:gh[pousr]_[A-Za-z0-9]{36}|github_pat_[A-Za-z0-9_]{22,})\b")]
    private static partial Regex GitHubPattern();

    [GeneratedRegex(@"\bAIza[0-9A-Za-z_-]{35}\b")]
    private static partial Regex GooglePattern();

    [GeneratedRegex(@"\bxox[abprs]-[A-Za-z0-9-]{10,}")]
    private static partial Regex SlackPattern();

    [GeneratedRegex(@"\b[A-Za-z0-9_~.-]{3}\dQ~[A-Za-z0-9_~.-]{31,34}")]
    private static partial Regex AzureSecretPattern();

    [GeneratedRegex(@"(?i)\b(?:AccountKey|SharedAccessKey|sig)=(?<key>[A-Za-z0-9+/%]{20,}={0,2})")]
    private static partial Regex AzureConnectionPattern();

    [GeneratedRegex(@"(?<![A-Za-z0-9+/])[A-Za-z0-9+/]{86}==")]
    private static partial Regex AzureAccountKeyPattern();

    [GeneratedRegex(@"\b[A-Za-z0-9._%+-]+@(?<domain>[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)*\.[A-Za-z]{2,})\b")]
    private static partial Regex EmailPattern();

    // A value after its label: key=value, "key": "value" (also escaped inside a string), --flag value,
    // and a label with a prefix such as DB_PASSWORD or access_token.
    [GeneratedRegex(@"(?i)(?<flag>(?<![\w-])--?[a-z0-9-]*?)?(?<label>password|passwd|pwd|passphrase|hasło|haslo|(?<![a-z])(?:secret|token|authorization)|(?:access|refresh|client|auth|session|api)[_-]?(?:token|secret)|api[ _-]?key)(?:\\?[""'])?(?(flag)(?:\s*=\s*|\s+(?!-))|\s*(?:=>|[:=])\s*)(?<scheme>(?:bearer|basic)\s+)?(?:\\?(?<quote>[""'])(?<value>(?:\\.|(?!\k<quote>)[^\\]){3,})|(?<value>[^\s""'\\][^\s""']{2,}))")]
    private static partial Regex LabelledPattern();

    // What stands for a value and is none.
    [GeneratedRegex(@"^(?:\$\{?[A-Za-z_]\w*\}?|%\w+%|<[^>]*>|\{\{.*|\[hidden\].*)$")]
    private static partial Regex PlaceholderPattern();

    [GeneratedRegex(@"\b[A-Z]{2}\d{2}(?:[ ]?[A-Z0-9]){11,30}\b")]
    private static partial Regex IbanPattern();

    [GeneratedRegex(@"(?<![\d-])(?:\d[ -]?){12,18}\d(?![\d-])")]
    private static partial Regex CardPattern();

    [GeneratedRegex(@"(?<!\d)\d{11}(?!\d)")]
    private static partial Regex PeselPattern();

    [GeneratedRegex(@"(?<![\d-])(?:\d{3}-?\d{3}-?\d{2}-?\d{2}|\d{3}-\d{2}-\d{2}-\d{3})(?![\d-])")]
    private static partial Regex NipPattern();

    [GeneratedRegex(@"[A-Za-z0-9+/_=-]{24,}")]
    private static partial Regex TokenPattern();

    [GeneratedRegex(@"\b[A-Za-z0-9]{16,}\b")]
    private static partial Regex KeyLikeRun();

    [GeneratedRegex(@"(?<![\d])\d{2}(?:[ ]?\d{4}){6}(?!\d)")]
    private static partial Regex AccountPattern();

    [GeneratedRegex(@"(?i)\bNIP\b")]
    private static partial Regex NipLabel();
}
