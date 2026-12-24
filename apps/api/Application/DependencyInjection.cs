using Application.Chat.Command;
using Application.Chat.Core;
using Application.Chat.Queries;
using Application.Guests.Command;
using Application.Guests.Core;
using Application.Guests.Queries;
using Application.Matchmaking.Command;
using Application.Matchmaking.Core;
using Application.Matchmaking.Queries;
using Application.Rooms.Command;
using Application.Rooms.Core;
using Application.Rooms.Queries;
using Domain.Matchmaking;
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
        services.AddSingleton(ReadMatchmakingSettings(configuration));
        services.AddScoped<MatchTicketReader>();
        services.AddScoped<AcceptMatch>();
        services.AddScoped<EnqueueMatch>();
        services.AddScoped<LeaveQueue>();
        services.AddScoped<DeclineMatch>();
        services.AddScoped<GetCurrentTicket>();
        services.AddScoped<MatchQueues>();
        services.AddScoped<CleanupMatchmaking>();
        return services;
    }

    private static MatchmakingSettings ReadMatchmakingSettings(IConfiguration configuration) =>
        new()
        {
            QueueTtl = TimeSpan.FromSeconds(
                ReadInt(configuration, "Matchmaking:QueueTtlSeconds", (int)MatchmakingLimits.QueueTtl.TotalSeconds)
            ),
            DisconnectGrace = TimeSpan.FromSeconds(
                ReadInt(
                    configuration,
                    "Matchmaking:DisconnectGraceSeconds",
                    (int)MatchmakingLimits.DisconnectGrace.TotalSeconds
                )
            ),
            SmallerGroupWait = TimeSpan.FromSeconds(
                ReadInt(
                    configuration,
                    "Matchmaking:SmallerGroupWaitSeconds",
                    (int)MatchmakingLimits.SmallerGroupWait.TotalSeconds
                )
            ),
            AcceptWindow = TimeSpan.FromSeconds(
                ReadInt(
                    configuration,
                    "Matchmaking:AcceptWindowSeconds",
                    (int)MatchmakingLimits.AcceptWindow.TotalSeconds
                )
            ),
            WorkerEnabled = !string.Equals(
                configuration["Matchmaking:WorkerEnabled"],
                "false",
                StringComparison.OrdinalIgnoreCase
            ),
            WorkerInterval = TimeSpan.FromMilliseconds(
                ReadInt(configuration, "Matchmaking:WorkerIntervalMs", 500)
            ),
        };

    private static int ReadInt(IConfiguration configuration, string key, int fallback) =>
        int.TryParse(configuration[key], out var value) && value >= 0 ? value : fallback;

    public static Task InitializeDatabaseAsync(
        this IServiceProvider services,
        bool seedDevelopmentData
    ) => services.MigrateAndSeedAsync(seedDevelopmentData);
}
