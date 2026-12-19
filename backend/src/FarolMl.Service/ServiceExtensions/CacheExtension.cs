using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FarolMl.Service.ServiceExtensions;

public static class CacheExtension
{
    public static IServiceCollection AddCache(
        this IServiceCollection services, IConfiguration config)
    {
        if (string.Equals(config["Cache:Provider"], "Redis",
                StringComparison.OrdinalIgnoreCase))
        {
            services.AddStackExchangeRedisCache(o =>
            {
                o.Configuration = config["Cache:Redis"] ?? "localhost:6379";
                o.InstanceName = "mpia:";
            });
        }
        else
        {
            services.AddDistributedMemoryCache();
        }
        return services;
    }
}
