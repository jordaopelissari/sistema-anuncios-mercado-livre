using FarolMl.Service.ServiceExtensions;
using FarolMl.Worker.Jobs;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

builder.Services.AddSerilogLogs(builder.Configuration,
    LogPart.Worker, builder.Environment.EnvironmentName,
    initializeSentrySdk: true);
builder.Services.AddCache(builder.Configuration);
builder.Services.AddRepositories();
builder.Services.AddServices(builder.Configuration);
builder.Services.AddQuartzJobs(builder.Configuration,
    (typeof(MercadoLivrePollingJob), "MercadoLivrePolling"),
    (typeof(WebhookProcessingJob), "WebhookProcessing"),
    (typeof(OutboxProcessingJob), "OutboxProcessing"),
    (typeof(TokenRefreshJob), "TokenRefresh"),
    (typeof(ImportJob), "Import"));

var host = builder.Build();

await host.Services.InitializeDatabaseAsync();
await host.RunAsync();
