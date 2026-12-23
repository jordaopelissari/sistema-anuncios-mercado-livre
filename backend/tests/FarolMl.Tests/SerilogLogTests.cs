using FarolMl.Service.ServiceExtensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Sentry;
using Sentry.Protocol;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace FarolMl.Tests;

public sealed class SerilogLogTests
{
    private sealed class CollectingSink(StringWriter writer) : ILogEventSink
    {
        private readonly SerilogPartFormatter _formatter = new();

        public void Emit(LogEvent logEvent) =>
            _formatter.Format(logEvent, writer);
    }

    [Fact]
    public void FormatterShowsPartAndRedactsSecrets()
    {
        var writer = new StringWriter();
        using var logger = new LoggerConfiguration()
            .Enrich.FromLogContext()
            .Enrich.With(new LogPartEnricher(LogPart.Worker))
            .WriteTo.Sink(new CollectingSink(writer))
            .CreateLogger();
        var scoped = logger
            .ForContext("SourceContext",
                "FarolMl.Service.ExternalServices.MercadoLivre." +
                "MercadoLivreOutboxService")
            .ForContext("Part", LogPart.Publish);

        scoped.Warning(
            "Publish falhou token={Token}", "abc123secret");

        var line = writer.ToString();
        Assert.Contains("warn [publish]", line);
        Assert.DoesNotContain("abc123secret", line);
    }

    [Fact]
    public void CategoryPartComesFromSourceContext()
    {
        var writer = new StringWriter();
        using var logger = new LoggerConfiguration()
            .Enrich.With(new LogPartEnricher(LogPart.Worker))
            .WriteTo.Sink(new CollectingSink(writer))
            .CreateLogger();

        logger.ForContext("SourceContext",
                "FarolMl.Service.ExternalServices.MercadoLivre." +
                "MercadoLivreApiIntegrationService")
            .Information("ML 429 em POST /items");

        Assert.Contains("info [ml]", writer.ToString());
    }

    [Fact]
    public void SentryScrubberRedactsMessageExceptionAndExtra()
    {
        var sentryEvent = new SentryEvent
        {
            Message = new SentryMessage
            {
                Message = "ML recusou access_token=abc123secret",
                Formatted = "ML recusou access_token=abc123secret",
            },
            SentryExceptions =
            [
                new SentryException
                {
                    Type = "HttpRequestException",
                    Value = "401 Bearer abc123secret",
                },
            ],
        };
        sentryEvent.SetExtra("Part", LogPart.Ml);
        sentryEvent.SetExtra(
            "Detail", "refresh_token=abc123secret");
        var breadcrumb = LogRedactor.ScrubBreadcrumb(new Breadcrumb(
            "POST /items token=abc123secret", "log",
            new Dictionary<string, string>
            {
                ["Part"] = LogPart.Publish,
                ["Detail"] = "access_token=abc123secret",
            },
            "FarolML", BreadcrumbLevel.Info));

        var scrubbed = LogRedactor.ScrubEvent(sentryEvent);

        Assert.DoesNotContain(
            "abc123secret", scrubbed.Message!.Formatted);
        Assert.DoesNotContain(
            "abc123secret",
            scrubbed.SentryExceptions!.Single().Value);
        Assert.DoesNotContain(
            "abc123secret", (string)scrubbed.Extra["Detail"]!);
        Assert.DoesNotContain("abc123secret", breadcrumb.Message);
        Assert.DoesNotContain(
            "abc123secret", breadcrumb.Data!["Detail"]);
        Assert.Equal(LogPart.Publish, breadcrumb.Data["Part"]);
        Assert.Equal(LogPart.Ml, scrubbed.Extra["Part"]);
    }

    [Fact]
    public void AddSerilogLogsWritesRollingFileByPart()
    {
        var directory = Directory.CreateTempSubdirectory(
            "farolml-serilog-");
        try
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Logging:LogLevel:Default"] = "Information",
                    ["Logging:FilePath"] = Path.Combine(
                        directory.FullName, "farolml-worker-.log"),
                    ["Sentry:Dsn"] = "",
                })
                .Build();
            var services = new ServiceCollection();
            services.AddSerilogLogs(
                config, LogPart.Worker, "Test",
                initializeSentrySdk: true);
            using (var provider = services.BuildServiceProvider())
            {
                var factory = provider
                    .GetRequiredService<ILoggerFactory>();
                var log = factory.CreateLogger(
                    "FarolMl.Worker.Jobs.OutboxProcessingJob");
                using (LogPart.Scope(log, LogPart.Publish))
                    log.LogInformation(
                        "Publish: anúncio publicado como MLB1.");
            }

            var files = directory.GetFiles("farolml-worker-*.log");
            var file = Assert.Single(files);
            var text = File.ReadAllText(file.FullName);
            Assert.Contains("[publish]", text);
            Assert.Contains("MLB1", text);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
