using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

namespace FarolMl.Service.ServiceExtensions;

public static class LogExtension
{
    public static ILoggingBuilder AddLogs(
        this ILoggingBuilder logging, IConfiguration config)
    {
        logging.ClearProviders();
        logging.AddConfiguration(config.GetSection("Logging"));
        logging.AddConsoleFormatter<
            RedactingConsoleFormatter, ConsoleFormatterOptions>(
            options => options.IncludeScopes = true);
        logging.AddConsole(options => options.FormatterName =
            RedactingConsoleFormatter.FormatterName);
        return logging;
    }
}
