using MpIa.Api.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.AddFarolMlApi();

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();
app.UseFarolMlPipeline();
app.MapControllers();
app.Run();
