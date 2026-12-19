using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace FarolMl.Service.ServiceExtensions;

public static partial class LogRedactor
{
    public static string Redact(string? value)
    {
        if (string.IsNullOrEmpty(value)) return value ?? "";
        var redacted = JwtPattern().Replace(value, "[redacted-jwt]");
        redacted = BearerPattern().Replace(redacted, "Bearer [redacted]");
        redacted = SecretPairPattern().Replace(
            redacted, "$1$2[redacted]");
        redacted = QuerySecretPattern().Replace(
            redacted, "$1[redacted]");
        redacted = EmailPattern().Replace(redacted, match =>
            "email#" + Hash(match.Value.ToLowerInvariant()));
        redacted = DocumentPattern().Replace(redacted, match =>
            "document#" + Hash(DigitsOnly(match.Value)));
        return redacted;
    }

    private static string Hash(string value) =>
        Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(value)))
            .ToLowerInvariant()[..12];

    private static string DigitsOnly(string value) =>
        new(value.Where(char.IsDigit).ToArray());

    [GeneratedRegex(
        @"\beyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\b")]
    private static partial Regex JwtPattern();

    [GeneratedRegex(@"\bBearer\s+[A-Za-z0-9._~+/=-]+",
        RegexOptions.IgnoreCase)]
    private static partial Regex BearerPattern();

    [GeneratedRegex(
        """(?i)["']?\b(password|passwd|pwd|senha|secret|client_secret|access_token|refresh_token|id_token|token|api[_-]?key|authorization|verification_code|auth_code)["']?(\s*[:=]\s*)("[^"]*"|'[^']*'|[^\s,;&}]+)""")]
    private static partial Regex SecretPairPattern();

    [GeneratedRegex(
        @"(?i)([?&](?:code|token|access_token|refresh_token|id_token|secret|password)=)[^&\s]+")]
    private static partial Regex QuerySecretPattern();

    [GeneratedRegex(
        @"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(
        @"\b(?:\d{3}\.\d{3}\.\d{3}-\d{2}|\d{2}\.\d{3}\.\d{3}/\d{4}-\d{2})\b")]
    private static partial Regex DocumentPattern();
}
