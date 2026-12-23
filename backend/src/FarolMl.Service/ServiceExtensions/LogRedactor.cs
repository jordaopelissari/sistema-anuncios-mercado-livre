using System.Collections;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Sentry;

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

    public static string RedactProperty(string key, string value) =>
        SecretKeyPattern().IsMatch(key) ? "[redacted]" : Redact(value);

    public static SentryEvent ScrubEvent(SentryEvent sentryEvent)
    {
        if (sentryEvent.Message is not null)
        {
            sentryEvent.Message.Message =
                Redact(sentryEvent.Message.Message);
            sentryEvent.Message.Formatted =
                Redact(sentryEvent.Message.Formatted);
            if (sentryEvent.Message.Params is not null)
                sentryEvent.Message.Params = sentryEvent.Message.Params
                    .Select(value => ScrubValue(value)!).ToList();
        }
        foreach (var exception in sentryEvent.SentryExceptions ?? [])
            exception.Value = Redact(exception.Value);
        foreach (var extra in sentryEvent.Extra.ToList())
            sentryEvent.SetExtra(extra.Key,
                extra.Value is string text
                    ? RedactProperty(extra.Key, text)
                    : ScrubValue(extra.Value));
        foreach (var tag in sentryEvent.Tags.ToList())
            sentryEvent.SetTag(
                tag.Key, RedactProperty(tag.Key, tag.Value));
        return sentryEvent;
    }

    public static Breadcrumb ScrubBreadcrumb(Breadcrumb breadcrumb) =>
        new(Redact(breadcrumb.Message), breadcrumb.Type ?? "default",
            breadcrumb.Data?.ToDictionary(
                entry => entry.Key,
                entry => RedactProperty(entry.Key, entry.Value)),
            breadcrumb.Category, breadcrumb.Level);

    private static object? ScrubValue(object? value) => value switch
    {
        string text => Redact(text),
        IDictionary dictionary => dictionary.Keys.Cast<object>()
            .ToDictionary(
                key => key, key => ScrubValue(dictionary[key])),
        IEnumerable items => items.Cast<object?>()
            .Select(ScrubValue).ToList(),
        _ => value,
    };

    private static string Hash(string value) =>
        Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(value)))
            .ToLowerInvariant()[..12];

    private static string DigitsOnly(string value) =>
        new(value.Where(char.IsDigit).ToArray());

    [GeneratedRegex(
        @"(?i)(password|passwd|pwd|senha|secret|token|api[-_]?key|authorization|auth[-_]?code|verification[-_]?code|credential)")]
    private static partial Regex SecretKeyPattern();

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
