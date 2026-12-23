using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Persistence;

namespace Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.AddPersistence(configuration);
        return services;
    }

    public static Task InitializeDatabaseAsync(
        this IServiceProvider services,
        bool seedDevelopmentData
    ) => services.MigrateAndSeedAsync(seedDevelopmentData);
}
