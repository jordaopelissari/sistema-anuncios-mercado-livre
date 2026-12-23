using Serilog.Core;
using Serilog.Events;

namespace FarolMl.Service.ServiceExtensions;

public sealed class LogPartEnricher(string hostPart) : ILogEventEnricher
{
    public void Enrich(
        LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        foreach (var property in logEvent.Properties.ToList())
        {
            if (property.Value is ScalarValue { Value: string text })
                logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(
                    property.Key,
                    LogRedactor.RedactProperty(property.Key, text)));
        }
        if (logEvent.Properties.ContainsKey("Part")) return;
        var category = logEvent.Properties.TryGetValue(
                "SourceContext", out var source)
            && source is ScalarValue { Value: string name }
            ? name : "";
        var part = category.Length == 0
            ? hostPart : LogPart.FromCategory(category);
        if (part == LogPart.Api && hostPart == LogPart.Worker)
            part = LogPart.Worker;
        logEvent.AddPropertyIfAbsent(
            propertyFactory.CreateProperty("Part", part));
    }
}
