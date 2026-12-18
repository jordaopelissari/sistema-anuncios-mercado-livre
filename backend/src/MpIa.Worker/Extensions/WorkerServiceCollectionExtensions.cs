using Microsoft.Extensions.Hosting;
using MpIa.Domain.Interfaces;
using MpIa.Service.Extensions;
using MpIa.Worker.Jobs;
using Quartz;

namespace MpIa.Worker.Extensions;

public sealed class QuartzJobOptions
{
    public bool Enabled { get; set; }
    public string Cron { get; set; } = "";
}

public static class WorkerServiceCollectionExtensions
{
    public static HostApplicationBuilder AddFarolMlWorker(
        this HostApplicationBuilder builder)
    {
        if (string.Equals(builder.Configuration["Cache:Provider"],
                "Redis", StringComparison.OrdinalIgnoreCase))
        {
            builder.Services.AddStackExchangeRedisCache(o =>
            {
                o.Configuration =
                    builder.Configuration["Cache:Redis"] ?? "localhost:6379";
                o.InstanceName = "mpia:";
            });
        }
        else
        {
            builder.Services.AddDistributedMemoryCache();
        }
        builder.Services.AddFarolMlServices(builder.Configuration);
        builder.Services.AddQuartz(options =>
        {
            options.UsePersistentStore(store =>
            {
                store.UseProperties = true;
                store.UseBinarySerializer();
                store.UsePostgres(
                    builder.Configuration.GetConnectionString("Postgres")
                    ?? string.Empty);
            });
            var jobs = builder.Configuration.GetSection("QuartzJobs")
                .Get<Dictionary<string, QuartzJobOptions>>()
                ?? new Dictionary<string, QuartzJobOptions>();
            AddJob<MercadoLivrePollingJob>(options, jobs, "MercadoLivrePolling");
            AddJob<WebhookProcessingJob>(options, jobs, "WebhookProcessing");
            AddJob<TokenRefreshJob>(options, jobs, "TokenRefresh");
            AddJob<ImportJob>(options, jobs, "Import");
        });
        builder.Services.AddQuartzHostedService(o =>
            o.WaitForJobsToComplete = true);
        return builder;
    }

    private static void AddJob<TJob>(
        IServiceCollectionQuartzConfigurator options,
        Dictionary<string, QuartzJobOptions> jobs, string name)
        where TJob : class, IJob
    {
        if (!jobs.TryGetValue(name, out var job) || !job.Enabled)
            return;
        var jobKey = new JobKey(name);
        options.AddJob<TJob>(jobKey);
        options.AddTrigger(trigger => trigger
            .ForJob(jobKey)
            .WithIdentity(name + "Trigger")
            .WithCronSchedule(job.Cron));
    }

    public static async Task InitializeDatabaseAsync(
        this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var bootstrap = scope.ServiceProvider
            .GetRequiredService<IDatabaseBootstrapService>();
        await bootstrap.ExecuteAsync();
    }
}
