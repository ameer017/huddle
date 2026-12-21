using Huddle.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace Huddle.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddHuddleInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var postgres = RequireConnectionString(configuration, "Postgres");
        var redis = RequireConnectionString(configuration, "Redis");

        services.AddDbContext<HuddleDbContext>(options => options.UseNpgsql(postgres));
        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var redisOptions = ConfigurationOptions.Parse(redis);
            redisOptions.AbortOnConnectFail = false;
            redisOptions.ConnectTimeout = 3000;
            return ConnectionMultiplexer.Connect(redisOptions);
        });
        services.AddSingleton(TimeProvider.System);
        services.AddHealthChecks()
            .AddCheck("api", () => HealthCheckResult.Healthy())
            .AddNpgSql(postgres, name: "postgres")
            .AddRedis(
                serviceProvider => serviceProvider.GetRequiredService<IConnectionMultiplexer>(),
                name: "redis");

        return services;
    }

    private static string RequireConnectionString(IConfiguration configuration, string name)
    {
        var value = configuration.GetConnectionString(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"Missing configuration value 'ConnectionStrings:{name}'.");
        }

        return value;
    }
}
