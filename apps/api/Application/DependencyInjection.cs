using Application.Chat.Command;
using Application.Chat.Core;
using Application.Chat.Queries;
using Application.Guests.Command;
using Application.Guests.Core;
using Application.Guests.Queries;
using Application.Rooms.Command;
using Application.Rooms.Core;
using Application.Rooms.Queries;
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
        services.AddSingleton<IRoomTokenService, RoomTokenService>();
        services.AddScoped<GuestSessionLookup>();
        services.AddScoped<CreateSession>();
        services.AddScoped<UpdateProfile>();
        services.AddScoped<AttestAge>();
        services.AddScoped<Logout>();
        services.AddScoped<GetCurrent>();
        services.AddScoped<RoomAccess>();
        services.AddScoped<RoomMembership>();
        services.AddScoped<CreateRoom>();
        services.AddScoped<JoinPublicRoom>();
        services.AddScoped<JoinInvitation>();
        services.AddScoped<LeaveRoom>();
        services.AddScoped<CloseRoom>();
        services.AddScoped<ListPublicRooms>();
        services.AddScoped<ListMyRooms>();
        services.AddScoped<ReissueInvitation>();
        services.AddScoped<GetRoom>();
        services.AddScoped<ListParticipants>();
        services.AddScoped<ChatHistory>();
        services.AddScoped<SendRoomMessage>();
        services.AddScoped<SetRoomTyping>();
        services.AddScoped<GetRoomSnapshot>();
        return services;
    }

    public static Task InitializeDatabaseAsync(
        this IServiceProvider services,
        bool seedDevelopmentData
    ) => services.MigrateAndSeedAsync(seedDevelopmentData);
}
