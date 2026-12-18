using FarolMl.Api.Extensions;
using FarolMl.Service.ServiceExtensions;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddLogs(builder.Configuration);
builder.AddFarolMlApi();
builder.Services.AddCache(builder.Configuration);
builder.Services.AddRepositories();
builder.Services.AddServices(builder.Configuration);

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();
app.UseFarolMlPipeline();
app.MapControllers();
app.Run();
