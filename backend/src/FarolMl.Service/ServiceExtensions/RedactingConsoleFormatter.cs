using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;

namespace FarolMl.Service.ServiceExtensions;

public sealed class RedactingConsoleFormatter(
    IOptionsMonitor<ConsoleFormatterOptions> options)
    : ConsoleFormatter(FormatterName)
{
    public const string FormatterName = "redacting";

    private const int MaxMessageLength = 2000;

    private readonly ConsoleFormatterOptions _options =
        options.CurrentValue;

    public override void Write<TState>(
        in LogEntry<TState> entry,
        IExternalScopeProvider? scopeProvider,
        TextWriter writer)
    {
        var message = entry.Formatter(entry.State, entry.Exception);
        if (string.IsNullOrEmpty(message) && entry.Exception is null)
            return;
        var part = LogPart.FromCategory(entry.Category);
        var scopes = new List<string>();
        if (_options.IncludeScopes && scopeProvider is not null)
            scopeProvider.ForEachScope(
                (scope, state) =>
                {
                    if (scope is IEnumerable<KeyValuePair<string, object>> pairs)
                    {
                        foreach (var pair in pairs)
                        {
                            if (pair.Key == "Part")
                                part = pair.Value?.ToString() ?? part;
                            else
                                state.Add(
                                    $"{pair.Key}={pair.Value}");
                        }
                    }
                    else if (scope is not null)
                    {
                        state.Add(scope.ToString() ?? "");
                    }
                },
                scopes);
        writer.Write(DateTimeOffset.UtcNow.ToString(
            "yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture));
        writer.Write(' ');
        writer.Write(Level(entry.LogLevel));
        writer.Write(" [");
        writer.Write(part);
        writer.Write("] ");
        writer.Write(entry.Category);
        if (scopes.Count > 0)
        {
            writer.Write(' ');
            writer.Write(LogRedactor.Redact(
                string.Join(' ', scopes)));
        }
        if (!string.IsNullOrEmpty(message))
        {
            writer.Write(' ');
            writer.Write(SingleLine(message));
        }
        writer.WriteLine();
        if (entry.Exception is not null)
            writer.WriteLine(LogRedactor.Redact(
                entry.Exception.ToString()));
    }

    private static string SingleLine(string message)
    {
        var redacted = LogRedactor.Redact(message)
            .Replace('\r', ' ')
            .Replace('\n', ' ');
        return redacted.Length <= MaxMessageLength
            ? redacted
            : redacted[..MaxMessageLength] + "…";
    }

    private static string Level(LogLevel level) => level switch
    {
        LogLevel.Trace => "trce",
        LogLevel.Debug => "dbug",
        LogLevel.Information => "info",
        LogLevel.Warning => "warn",
        LogLevel.Error => "fail",
        LogLevel.Critical => "crit",
        _ => "info",
    };
}
