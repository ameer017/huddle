using Application.Activities.Command;
using Application.Activities.Core;
using Application.Activities.Queries;
using Application.Chat.Command;
using Application.Chat.Core;
using Application.Chat.Queries;
using Application.Guests.Command;
using Application.Guests.Core;
using Application.Guests.Queries;
using Application.Matchmaking.Command;
using Application.Matchmaking.Core;
using Application.Matchmaking.Queries;
using Application.Moderation.Command;
using Application.Moderation.Core;
using Application.Moderation.Queries;
using Application.Presence.Command;
using Application.Presence.Queries;
using Application.Rooms.Command;
using Application.Rooms.Core;
using Application.Rooms.Queries;
using Domain.Activities;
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
        services.AddScoped<HeartbeatLobbyPresence>();
        services.AddScoped<ListLobbyPresence>();
        services.AddScoped<MatchQueues>();
        services.AddScoped<CleanupMatchmaking>();
        services.AddSingleton(ReadActivitySettings(configuration));
        services.AddHttpClient<IWouldYouRatherSource, DumbApisWouldYouRatherSource>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(5);
            client.MaxResponseContentBufferSize = 64 * 1024;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddSingleton<TriviaCategoryCache>();
        services.AddHttpClient<ITriviaSource, OpenTriviaDbSource>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(8);
            client.MaxResponseContentBufferSize = 64 * 1024;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.TryAddSingleton<IActivityNotifier, NullActivityNotifier>();
        services.AddScoped<ActivityPlayLoader>();
        services.AddScoped<ActivityViewFactory>();
        services.AddScoped<EnsurePendingActivity>();
        services.AddScoped<AbandonActivity>();
        services.AddScoped<AdvanceActivities>();
        services.AddScoped<CleanupActivities>();
        services.AddScoped<StartActivity>();
        services.AddScoped<SubmitActivityAction>();
        services.AddScoped<GetActivitySnapshot>();
        services.AddScoped<GetTriviaCategories>();
        services.AddScoped<AuditWriter>();
        services.AddScoped<RoomSafety>();
        services.AddScoped<SharedRoom>();
        services.AddScoped<ReportParticipant>();
        services.AddScoped<BlockParticipant>();
        services.AddScoped<UnblockParticipant>();
        services.AddScoped<ListBlockedGuests>();
        services.AddScoped<MuteParticipant>();
        services.AddScoped<UnmuteParticipant>();
        services.AddScoped<ListMutedGuests>();
        services.AddScoped<KickParticipant>();
        services.AddScoped<HostMuteParticipant>();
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

    private static ActivitySettings ReadActivitySettings(IConfiguration configuration) =>
        new()
        {
            WorkerEnabled = !string.Equals(
                configuration["Activities:WorkerEnabled"],
                "false",
                StringComparison.OrdinalIgnoreCase
            ),
            WorkerInterval = TimeSpan.FromMilliseconds(
                ReadInt(configuration, "Activities:WorkerIntervalMs", 500)
            ),
            WouldYouRatherUrl = string.IsNullOrWhiteSpace(
                configuration["Activities:WouldYouRatherUrl"]
            )
                ? DumbApisWouldYouRatherSource.DefaultUrl
                : configuration["Activities:WouldYouRatherUrl"]!,
            TriviaUrl = string.IsNullOrWhiteSpace(configuration["Activities:TriviaUrl"])
                ? OpenTriviaDbSource.DefaultQuestionsUrl
                : configuration["Activities:TriviaUrl"]!,
            TriviaCategoriesUrl = string.IsNullOrWhiteSpace(
                configuration["Activities:TriviaCategoriesUrl"]
            )
                ? OpenTriviaDbSource.DefaultCategoriesUrl
                : configuration["Activities:TriviaCategoriesUrl"]!,
            Timing = new ActivityTiming
            {
                RoundCount = ReadInt(configuration, "Activities:RoundCount", ActivityLimits.RoundCount),
                ImpostorRoundCount = ReadInt(
                    configuration,
                    "Activities:ImpostorRoundCount",
                    ActivityLimits.ImpostorRoundCount
                ),
                WouldYouRatherVote = TimeSpan.FromSeconds(
                    ReadInt(
                        configuration,
                        "Activities:WouldYouRatherVoteSeconds",
                        (int)ActivityLimits.WouldYouRatherVote.TotalSeconds
                    )
                ),
                WouldYouRatherReveal = TimeSpan.FromSeconds(
                    ReadInt(
                        configuration,
                        "Activities:WouldYouRatherRevealSeconds",
                        (int)ActivityLimits.WouldYouRatherReveal.TotalSeconds
                    )
                ),
                WouldYouRatherDiscussion = TimeSpan.FromSeconds(
                    ReadInt(
                        configuration,
                        "Activities:WouldYouRatherDiscussionSeconds",
                        (int)ActivityLimits.WouldYouRatherDiscussion.TotalSeconds
                    )
                ),
                TriviaAnswer = TimeSpan.FromSeconds(
                    ReadInt(
                        configuration,
                        "Activities:TriviaAnswerSeconds",
                        (int)ActivityLimits.TriviaAnswer.TotalSeconds
                    )
                ),
                TriviaReveal = TimeSpan.FromSeconds(
                    ReadInt(
                        configuration,
                        "Activities:TriviaRevealSeconds",
                        (int)ActivityLimits.TriviaReveal.TotalSeconds
                    )
                ),
                TriviaDiscussion = TimeSpan.FromSeconds(
                    ReadInt(
                        configuration,
                        "Activities:TriviaDiscussionSeconds",
                        (int)ActivityLimits.TriviaDiscussion.TotalSeconds
                    )
                ),
                ImpostorRoles = TimeSpan.FromSeconds(
                    ReadInt(
                        configuration,
                        "Activities:ImpostorRolesSeconds",
                        (int)ActivityLimits.ImpostorRoles.TotalSeconds
                    )
                ),
                ImpostorClue = TimeSpan.FromSeconds(
                    ReadInt(
                        configuration,
                        "Activities:ImpostorClueSeconds",
                        (int)ActivityLimits.ImpostorClue.TotalSeconds
                    )
                ),
                ImpostorDiscussion = TimeSpan.FromSeconds(
                    ReadInt(
                        configuration,
                        "Activities:ImpostorDiscussionSeconds",
                        (int)ActivityLimits.ImpostorDiscussion.TotalSeconds
                    )
                ),
                ImpostorVote = TimeSpan.FromSeconds(
                    ReadInt(
                        configuration,
                        "Activities:ImpostorVoteSeconds",
                        (int)ActivityLimits.ImpostorVote.TotalSeconds
                    )
                ),
                ImpostorReveal = TimeSpan.FromSeconds(
                    ReadInt(
                        configuration,
                        "Activities:ImpostorRevealSeconds",
                        (int)ActivityLimits.ImpostorReveal.TotalSeconds
                    )
                ),
            },
        };

    private static int ReadInt(IConfiguration configuration, string key, int fallback) =>
        int.TryParse(configuration[key], out var value) && value >= 0 ? value : fallback;

    public static Task InitializeDatabaseAsync(
        this IServiceProvider services,
        bool seedDevelopmentData
    ) => services.MigrateAndSeedAsync(seedDevelopmentData);
}
