using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Sentry;
using Sentry.Serilog;
using Serilog;
using Serilog.Events;

namespace FarolMl.Service.ServiceExtensions;

public static class LogExtension
{
    public static IServiceCollection AddSerilogLogs(
        this IServiceCollection services, IConfiguration config,
        string hostPart, string environmentName,
        bool initializeSentrySdk)
    {
        var formatter = new SerilogPartFormatter();
        var filePath = config["Logging:FilePath"];
        if (string.IsNullOrWhiteSpace(filePath))
            filePath = $"logs/farolml-{hostPart}-.log";
        var retainedFiles = Math.Clamp(
            config.GetValue("Logging:RetainedFileCountLimit", 14), 1, 90);
        var fileSizeLimit = Math.Clamp(
            config.GetValue("Logging:FileSizeLimitBytes", 10_485_760L),
            1_048_576L, 104_857_600L);
        var sentryDsn = config["Sentry:Dsn"] ?? "";
        if (initializeSentrySdk && sentryDsn.Length > 0)
            SentrySdk.Init(options =>
            {
                options.Dsn = sentryDsn;
                options.Environment = environmentName;
                options.SendDefaultPii = false;
                options.TracesSampleRate = 0;
                options.SetBeforeSend(LogRedactor.ScrubEvent);
                options.SetBeforeBreadcrumb(
                    LogRedactor.ScrubBreadcrumb);
            });
        services.AddSerilog((_, logger) =>
        {
            logger
                .MinimumLevel.Is(Level(config, "Default"))
                .Enrich.FromLogContext()
                .Enrich.With(new LogPartEnricher(hostPart))
                .Enrich.WithProperty("Application", "FarolML")
                .Enrich.WithProperty("HostPart", hostPart)
                .WriteTo.Console(formatter)
                .WriteTo.File(
                    formatter, filePath,
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: retainedFiles,
                    fileSizeLimitBytes: fileSizeLimit,
                    rollOnFileSizeLimit: true,
                    shared: true);
            foreach (var entry in config
                         .GetSection("Logging:LogLevel").GetChildren())
            {
                if (entry.Key == "Default") continue;
                logger.MinimumLevel.Override(
                    entry.Key, Level(config, entry.Key));
            }
            if (sentryDsn.Length > 0)
                logger.WriteTo.Sentry(options =>
                {
                    options.MinimumBreadcrumbLevel =
                        LogEventLevel.Information;
                    options.MinimumEventLevel = LogEventLevel.Error;
                });
        });
        return services;
    }

    private static LogEventLevel Level(
        IConfiguration config, string key) =>
        Enum.TryParse<LogEventLevel>(
            config[$"Logging:LogLevel:{key}"], true, out var level)
            ? level
            : config[$"Logging:LogLevel:{key}"] switch
            {
                "Trace" => LogEventLevel.Verbose,
                "Critical" => LogEventLevel.Fatal,
                "None" => LogEventLevel.Fatal,
                _ => LogEventLevel.Information,
            };
}
