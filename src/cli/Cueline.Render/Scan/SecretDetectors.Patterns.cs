using System.Text.RegularExpressions;

namespace Cueline.Render.Scan;

internal static partial class SecretDetectors
{
    [GeneratedRegex(@"(?i)(?:\b[a-z] ?: ?[\\/|] ?Users ?[\\/|] ?|(?<![\w.\\/|~-])/(?:home|Users)/)(?<name>[^\\/|\s""'<>:*?%$]{1,64}?)(?= ?[\\/|]|\s|$|[""'>),;])")]
    private static partial Regex UserFolderPattern();

    [GeneratedRegex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----")]
    private static partial Regex PrivateKeyPattern();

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

    [GeneratedRegex(@"(?i)\b(?<label>password|passwd|pwd|passphrase|hasło|haslo|secret|api[ _-]?key|token)\s*[:=]\s*(?<value>\S{3,})")]
    private static partial Regex PasswordPattern();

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
