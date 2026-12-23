using System.Globalization;
using Serilog.Events;
using Serilog.Formatting;

namespace FarolMl.Service.ServiceExtensions;

public sealed class SerilogPartFormatter : ITextFormatter
{
    private const int MaxMessageLength = 2000;

    public void Format(LogEvent logEvent, TextWriter output)
    {
        output.Write(logEvent.Timestamp.UtcDateTime.ToString(
            "yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture));
        output.Write(' ');
        output.Write(Level(logEvent.Level));
        output.Write(" [");
        output.Write(Text(logEvent, "Part", LogPart.Api));
        output.Write("] ");
        output.Write(Text(logEvent, "SourceContext", "FarolML"));
        foreach (var property in logEvent.Properties)
        {
            if (property.Key is "Part" or "SourceContext"
                or "Application" or "HostPart") continue;
            output.Write(' ');
            output.Write(property.Key);
            output.Write('=');
            output.Write(LogRedactor.RedactProperty(
                property.Key, property.Value.ToString().Trim('"')));
        }
        var message = SingleLine(logEvent.RenderMessage(
            CultureInfo.InvariantCulture));
        if (message.Length > 0)
        {
            output.Write(' ');
            output.Write(message);
        }
        output.WriteLine();
        if (logEvent.Exception is not null)
            output.WriteLine(LogRedactor.Redact(
                logEvent.Exception.ToString()));
    }

    private static string Text(
        LogEvent logEvent, string key, string fallback) =>
        logEvent.Properties.TryGetValue(key, out var value)
            && value is ScalarValue { Value: string text }
            && text.Length > 0
            ? text : fallback;

    private static string SingleLine(string message)
    {
        var redacted = LogRedactor.Redact(message)
            .Replace('\r', ' ')
            .Replace('\n', ' ');
        return redacted.Length <= MaxMessageLength
            ? redacted
            : redacted[..MaxMessageLength] + "…";
    }

    private static string Level(LogEventLevel level) => level switch
    {
        LogEventLevel.Verbose => "trce",
        LogEventLevel.Debug => "dbug",
        LogEventLevel.Information => "info",
        LogEventLevel.Warning => "warn",
        LogEventLevel.Error => "fail",
        LogEventLevel.Fatal => "crit",
        _ => "info",
    };
}
