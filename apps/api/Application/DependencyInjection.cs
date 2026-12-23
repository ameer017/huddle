using Application.Guests.Command;
using Application.Guests.Core;
using Application.Guests.Queries;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IGuestTokenService, GuestTokenService>();
        services.AddScoped<GuestSessionLookup>();
        services.AddScoped<CreateSession>();
        services.AddScoped<UpdateProfile>();
        services.AddScoped<AttestAge>();
        services.AddScoped<Logout>();
        services.AddScoped<GetCurrent>();
        return services;
    }

    public static Task InitializeDatabaseAsync(
        this IServiceProvider services,
        bool seedDevelopmentData
    ) => services.MigrateAndSeedAsync(seedDevelopmentData);
}
