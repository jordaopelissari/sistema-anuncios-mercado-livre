using Microsoft.Extensions.DependencyInjection;
using MpIa.Domain.Interfaces;

namespace MpIa.Service.ServiceExtensions;

public static class DatabaseExtension
{
    public static async Task InitializeDatabaseAsync(
        this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var bootstrap = scope.ServiceProvider
            .GetRequiredService<IDatabaseBootstrapService>();
        await bootstrap.ExecuteAsync();
    }
}
