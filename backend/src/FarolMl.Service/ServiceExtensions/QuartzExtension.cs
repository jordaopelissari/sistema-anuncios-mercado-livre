using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Quartz;

namespace FarolMl.Service.ServiceExtensions;

public sealed class QuartzJobOptions
{
    public bool Enabled { get; set; }
    public string Cron { get; set; } = "";
}

public static class QuartzExtension
{
    public static IServiceCollection AddQuartzJobs(
        this IServiceCollection services, IConfiguration config,
        params (Type JobType, string Name)[] jobs)
    {
        services.AddQuartz(options =>
        {
            options.UsePersistentStore(store =>
            {
                store.UseProperties = true;
                store.UseBinarySerializer();
                store.UsePostgres(
                    config.GetConnectionString("Postgres") ?? string.Empty);
            });
            var settings = config.GetSection("QuartzJobs")
                .Get<Dictionary<string, QuartzJobOptions>>()
                ?? new Dictionary<string, QuartzJobOptions>();
            foreach (var (jobType, name) in jobs)
            {
                if (!settings.TryGetValue(name, out var job) || !job.Enabled)
                    continue;
                var jobKey = new JobKey(name);
                options.AddJob(jobType, jobKey);
                options.AddTrigger(trigger => trigger
                    .ForJob(jobKey)
                    .WithIdentity(name + "Trigger")
                    .WithCronSchedule(job.Cron));
            }
        });
        services.AddQuartzHostedService(o =>
            o.WaitForJobsToComplete = true);
        return services;
    }
}
