using Domain.Guests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Persistence.Guests;

namespace Persistence;

public static class DependencyInjection
{
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var connectionString = configuration.GetConnectionString("Sqlite");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string 'Sqlite' is missing.");
        }

        services.AddDbContext<HuddleDbContext>(options => options.UseSqlite(connectionString));
        services.AddScoped<IGuestSessionStore, GuestSessionStore>();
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
}
