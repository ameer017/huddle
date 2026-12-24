using Domain.Guests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Persistence.Guests;
using StackExchange.Redis;

namespace Persistence;

public static class DependencyInjection
{
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var sqlite = RequireConnectionString(configuration, "Sqlite");
        var redis = RequireConnectionString(configuration, "Redis");

        services.AddDbContext<HuddleDbContext>(options => options.UseSqlite(sqlite));
        services.AddScoped<IGuestSessionStore, GuestSessionStore>();
        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var redisOptions = ConfigurationOptions.Parse(redis);
            redisOptions.AbortOnConnectFail = false;
            redisOptions.ConnectTimeout = 3000;
            return ConnectionMultiplexer.Connect(redisOptions);
        });
        services
            .AddHealthChecks()
            .AddCheck("api", () => HealthCheckResult.Healthy())
            .AddDbContextCheck<HuddleDbContext>("sqlite")
            .AddRedis(
                serviceProvider => serviceProvider.GetRequiredService<IConnectionMultiplexer>(),
                name: "redis"
            );

        return services;
    }

    public static async Task MigrateAndSeedAsync(
        this IServiceProvider services,
        bool seedDevelopmentData
    )
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<HuddleDbContext>();
        await context.Database.MigrateAsync();

        if (!seedDevelopmentData)
        {
            return;
        }

        await DbInitializer.SeedData(context);
    }

    private static string RequireConnectionString(IConfiguration configuration, string name)
    {
        var value = configuration.GetConnectionString(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"Connection string '{name}' is missing.");
        }

        return value;
    }
}
