using Domain.Activities;
using Domain.Chat;
using Domain.Guests;
using Domain.Matchmaking;
using Domain.Moderation;
using Domain.Presence;
using Domain.RateLimiting;
using Domain.Rooms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Persistence.Activities;
using Persistence.Chat;
using Persistence.Guests;
using Persistence.Matchmaking;
using Persistence.Moderation;
using Persistence.Presence;
using Persistence.RateLimiting;
using Persistence.Rooms;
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

        services.AddSingleton<SqlitePragmaInterceptor>();
        services.AddDbContext<HuddleDbContext>(
            (provider, options) =>
                options
                    .UseSqlite(sqlite)
                    .AddInterceptors(provider.GetRequiredService<SqlitePragmaInterceptor>())
        );
        services.AddScoped<IGuestSessionStore, GuestSessionStore>();
        services.AddScoped<IRoomStore, RoomStore>();
        services.AddScoped<IMessageStore, MessageStore>();
        services.AddScoped<IModerationStore, ModerationStore>();
        services.AddScoped<IActivityStore, ActivityStore>();
        services.AddScoped<IMatchmakingStore, MatchmakingStore>();
        services.AddScoped<IActivitySessionStore, ActivitySessionStore>();
        services.AddSingleton<IMatchQueue, RedisMatchQueue>();
        services.AddSingleton<IMatchLobbyPresence, RedisMatchLobbyPresence>();
        services.AddSingleton<IRoomPresence, RedisRoomPresence>();
        services.AddSingleton<ILobbyPresence, RedisLobbyPresence>();
        services.AddSingleton<IRateLimitCounter, RedisRateLimitCounter>();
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
