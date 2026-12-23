using FarolMl.Api.Extensions;
using FarolMl.Service.ServiceExtensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilogLogs(builder.Configuration,
    LogPart.Api, builder.Environment.EnvironmentName,
    initializeSentrySdk: false);
builder.AddFarolMlApi();
builder.Services.AddCache(builder.Configuration);
builder.Services.AddRepositories();
builder.Services.AddServices(builder.Configuration);

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();
app.UseFarolMlPipeline();
app.MapControllers();
app.Run();
