using MpIa.Worker.Extensions;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

builder.AddFarolMlWorker();

var host = builder.Build();

await host.Services.InitializeDatabaseAsync();
await host.RunAsync();
