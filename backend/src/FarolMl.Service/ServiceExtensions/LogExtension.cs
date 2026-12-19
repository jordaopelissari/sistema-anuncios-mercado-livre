using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FarolMl.Service.ServiceExtensions;

public static class LogExtension
{
    public static ILoggingBuilder AddLogs(
        this ILoggingBuilder logging, IConfiguration config)
    {
        logging.ClearProviders();
        logging.AddConfiguration(config.GetSection("Logging"));
        logging.AddConsole();
        return logging;
    }
}
