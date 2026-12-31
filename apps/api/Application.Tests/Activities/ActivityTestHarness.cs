using System.Text.Json;
using Application.Activities.Command;
using Application.Activities.Core;
using Application.Activities.Queries;
using Application.Guests.Core;
using Application.Moderation.Command;
using Application.Moderation.Core;
using Application.Rooms.Command;
using Application.Rooms.Core;
using Application.Tests.Moderation;
using Domain.Activities;
using Domain.Guests;
using Domain.Matchmaking;
using Domain.Rooms;

namespace Application.Tests.Activities;

internal sealed class ActivityTestHarness
{
    public static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    private ActivityTestHarness(
        InMemoryGuestSessionStore guests,
        InMemoryActivitySessionStore sessions,
        AdjustableTimeProvider clock,
        Application.Guests.Command.CreateSession createSession,
        Application.Guests.Command.AttestAge attestAge,
        Application.Guests.Command.UpdateProfile updateProfile,
        CreateRoom createRoom,
        JoinPublicRoom join,
        StartActivity start,
        SubmitActivityAction submit,
        GetActivitySnapshot snapshot,
        AdvanceActivities advance,
        BlockParticipant block,
        InMemoryModerationStore moderation
    )
    {
        Guests = guests;
        Sessions = sessions;
        Clock = clock;
        CreateSession = createSession;
        AttestAge = attestAge;
        UpdateProfile = updateProfile;
        CreateRoom = createRoom;
        Join = join;
        Start = start;
        Submit = submit;
        Snapshot = snapshot;
        Advance = advance;
        Block = block;
        Moderation = moderation;
    }

    public InMemoryGuestSessionStore Guests { get; }
    public InMemoryActivitySessionStore Sessions { get; }
    public AdjustableTimeProvider Clock { get; }
    public Application.Guests.Command.CreateSession CreateSession { get; }
    public Application.Guests.Command.AttestAge AttestAge { get; }
    public Application.Guests.Command.UpdateProfile UpdateProfile { get; }
    public CreateRoom CreateRoom { get; }
    public JoinPublicRoom Join { get; }
    public StartActivity Start { get; }
    public SubmitActivityAction Submit { get; }
    public GetActivitySnapshot Snapshot { get; }
    public AdvanceActivities Advance { get; }
    public BlockParticipant Block { get; }
    public InMemoryModerationStore Moderation { get; }
    public List<GuestSessionIssue> Players { get; } = [];
    public string RoomPublicId { get; set; } = "";
    public GuestSessionIssue Host => Players[0];
    public GuestSessionIssue Guest => Players[1];
    public string HostPublicId => PublicId(Host);
    public string GuestPublicId => PublicId(Guest);

    public static ActivityTestHarness Create()
    {
        var guests = new InMemoryGuestSessionStore();
        var rooms = new InMemoryRoomStore();
        var sessions = new InMemoryActivitySessionStore();
        var activities = new InMemoryActivityStore();
        var guestTokens = new GuestTokenService();
        var roomTokens = new RoomTokenService();
        var clock = new AdjustableTimeProvider(Now);
        var lookup = new GuestSessionLookup(guests, guestTokens, clock);
        var access = new RoomAccess(rooms, clock);
        var moderation = new InMemoryModerationStore();
        var safety = new RoomSafety(moderation, guests, rooms);
        var membership = new RoomMembership(rooms, safety, clock);
        var loader = new ActivityPlayLoader(sessions);
        var views = new ActivityViewFactory(guests, activities, safety);
        var settings = new ActivitySettings();
        var notifier = new NullActivityNotifier();
        var pending = new EnsurePendingActivity(sessions, activities, rooms, clock);
        var advance = new AdvanceActivities(
            sessions,
            activities,
            rooms,
            loader,
            notifier,
            settings,
            clock
        );
        return new ActivityTestHarness(
            guests,
            sessions,
            clock,
            new Application.Guests.Command.CreateSession(guests, guestTokens, lookup, clock),
            new Application.Guests.Command.AttestAge(guests, lookup, clock),
            new Application.Guests.Command.UpdateProfile(guests, lookup, clock),
            new CreateRoom(rooms, lookup, roomTokens, clock),
            new JoinPublicRoom(rooms, lookup, access, membership),
            new StartActivity(
                sessions,
                activities,
                rooms,
                lookup,
                access,
                pending,
                loader,
                views,
                notifier,
                new FixedWouldYouRatherSource(),
                new FixedTriviaSource(),
                settings,
                clock
            ),
            new SubmitActivityAction(
                sessions,
                activities,
                lookup,
                access,
                loader,
                views,
                advance,
                notifier,
                safety,
                clock
            ),
            new GetActivitySnapshot(
                sessions,
                guests,
                rooms,
                lookup,
                access,
                loader,
                views,
                advance
            ),
            advance,
            new BlockParticipant(
                moderation,
                lookup,
                new SharedRoom(guests, access),
                new AuditWriter(moderation, clock),
                clock
            ),
            moderation
        );
    }

    public static async Task<ActivityTestHarness> StartedAsync(string activity, int playerCount)
    {
        var harness = Create();
        var names = new[] { "Maple", "Otto", "Pax", "Rio" };
        var avatars = new[] { "fox", "moon", "bunny", "bear" };
        for (var index = 0; index < playerCount; index++)
        {
            harness.Players.Add(await harness.OnboardAsync(names[index], avatars[index]));
        }

        var created = await harness.CreateRoom.ExecuteAsync(
            harness.Host.RawToken,
            new CreateRoomRequest("Game night", "public", 8)
        );
        harness.RoomPublicId = created.PublicId;
        foreach (var player in harness.Players.Skip(1))
        {
            await harness.Join.ExecuteAsync(player.RawToken, created.PublicId);
        }

        await harness.Start.ExecuteAsync(
            harness.Host.RawToken,
            created.PublicId,
            new StartActivityRequest(activity)
        );
        return harness;
    }

    public string PublicId(GuestSessionIssue player) =>
        Guests
            .Sessions.Single(session =>
                session.TokenHash == new GuestTokenService().HashToken(player.RawToken!)
            )
            .PublicId;

    public ActivitySession CurrentSession => Sessions.Sessions.Single();

    public TriviaQuestion CurrentTriviaQuestion()
    {
        var session = CurrentSession;
        var deck = ActivityJson.Deserialize<TriviaDeck>(session.SecretState);
        return deck.Questions[session.CurrentRound - 1];
    }

    public ImpostorSecretState CurrentImpostorSecret()
    {
        var session = CurrentSession;
        var round = Sessions.Rounds.Single(item =>
            item.SessionId == session.Id && item.RoundNumber == session.CurrentRound
        );
        return ActivityJson.Deserialize<ImpostorSecretState>(round.SecretState);
    }

    public async Task<ActivitySnapshot> SnapshotFor(GuestSessionIssue player) =>
        await Snapshot.ExecuteAsync(player.RawToken, RoomPublicId);

    public static string Json(ActivitySnapshot snapshot) =>
        JsonSerializer.Serialize(snapshot, ActivityJson.Options);

    public async Task<GuestSessionIssue> OnboardAsync(string nickname, string avatarId)
    {
        var issued = await CreateSession.ExecuteAsync(null);
        await AttestAge.ExecuteAsync(issued.RawToken);
        await UpdateProfile.ExecuteAsync(
            issued.RawToken,
            new GuestProfileUpdate(nickname, avatarId)
        );
        return issued;
    }
}

internal sealed class AdjustableTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow;

    public AdjustableTimeProvider(DateTimeOffset utcNow)
    {
        _utcNow = utcNow;
    }

    public void Advance(TimeSpan duration) => _utcNow += duration;

    public override DateTimeOffset GetUtcNow() => _utcNow;
}

internal sealed class InMemoryActivityStore : IActivityStore
{
    public Task<Activity?> GetBySlugAsync(
        string slug,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(ActivityCatalog.FindBySlug(slug));

    public Task<Activity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(ActivityCatalog.All.FirstOrDefault(activity => activity.Id == id));
}

internal sealed class InMemoryActivitySessionStore : IActivitySessionStore
{
    public List<ActivitySession> Sessions { get; } = [];
    public List<ActivityParticipant> Participants { get; } = [];
    public List<ActivityRound> Rounds { get; } = [];
    public List<ActivityResponse> Responses { get; } = [];

    public Task<ActivitySession?> GetByRoomIdAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            Sessions
                .Where(session => session.RoomId == roomId)
                .OrderByDescending(session => session.CreatedAt)
                .FirstOrDefault()
        );

    public Task<ActivitySession?> GetOpenByRoomIdAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            Sessions.FirstOrDefault(session => session.RoomId == roomId && session.IsOpen)
        );

    public Task<IReadOnlyList<ActivitySession>> ListLiveAsync(
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<ActivitySession>>(Sessions.Where(session => session.IsLive).ToList());

    public Task<IReadOnlyList<ActivityParticipant>> ListParticipantsAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<ActivityParticipant>>(
            Participants.Where(participant => participant.SessionId == sessionId).ToList()
        );

    public Task<IReadOnlyList<ActivityRound>> ListRoundsAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<ActivityRound>>(
            Rounds.Where(round => round.SessionId == sessionId).ToList()
        );

    public Task<IReadOnlyList<ActivityResponse>> ListResponsesAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<ActivityResponse>>(
            Responses.Where(response => response.SessionId == sessionId).ToList()
        );

    public Task AddSessionAsync(ActivitySession session, CancellationToken cancellationToken = default)
    {
        Sessions.Add(session);
        return Task.CompletedTask;
    }

    public Task AddParticipantAsync(
        ActivityParticipant participant,
        CancellationToken cancellationToken = default
    )
    {
        Participants.Add(participant);
        return Task.CompletedTask;
    }

    public Task AddRoundAsync(ActivityRound round, CancellationToken cancellationToken = default)
    {
        Rounds.Add(round);
        return Task.CompletedTask;
    }

    public Task AddResponseAsync(
        ActivityResponse response,
        CancellationToken cancellationToken = default
    )
    {
        Responses.Add(response);
        return Task.CompletedTask;
    }

    public Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> work,
        CancellationToken cancellationToken = default
    ) => work(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

internal sealed class InMemoryGuestSessionStore : IGuestSessionStore
{
    public List<GuestSession> Sessions { get; } = [];

    public Task<GuestSession?> GetByTokenHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(Sessions.FirstOrDefault(session => session.TokenHash == tokenHash));

    public Task<GuestSession?> GetByPublicIdAsync(
        string publicId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(Sessions.FirstOrDefault(session => session.PublicId == publicId));

    public Task<GuestSession?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(Sessions.FirstOrDefault(session => session.Id == id));

    public Task AddAsync(GuestSession session, CancellationToken cancellationToken = default)
    {
        Sessions.Add(session);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

internal sealed class InMemoryRoomStore : IRoomStore
{
    public List<Room> Rooms { get; } = [];
    public List<RoomParticipant> Participants { get; } = [];
    public List<RoomInvitation> Invites { get; } = [];

    public Task<Room?> GetByPublicIdAsync(
        string publicId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(Rooms.FirstOrDefault(room => room.PublicId == publicId));

    public Task<Room?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Rooms.FirstOrDefault(room => room.Id == id));

    public Task<IReadOnlyList<Room>> ListActivePublicAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<Room>>([]);

    public Task<IReadOnlyList<Room>> ListActiveForGuestAsync(
        Guid guestSessionId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<Room>>([]);

    public Task AddRoomAsync(Room room, CancellationToken cancellationToken = default)
    {
        Rooms.Add(room);
        return Task.CompletedTask;
    }

    public Task AddParticipantAsync(
        RoomParticipant participant,
        CancellationToken cancellationToken = default
    )
    {
        Participants.Add(participant);
        return Task.CompletedTask;
    }

    public Task AddInvitationAsync(
        RoomInvitation invitation,
        CancellationToken cancellationToken = default
    )
    {
        Invites.Add(invitation);
        return Task.CompletedTask;
    }

    public Task<RoomParticipant?> GetActiveParticipantAsync(
        Guid roomId,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            Participants.FirstOrDefault(participant =>
                participant.RoomId == roomId
                && participant.GuestSessionId == guestSessionId
                && participant.IsActive
            )
        );

    public Task<IReadOnlyList<RoomParticipant>> ListActiveParticipantsAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<RoomParticipant>>(
            Participants.Where(participant => participant.RoomId == roomId && participant.IsActive).ToList()
        );

    public Task<int> CountActiveParticipantsAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            Participants.Count(participant => participant.RoomId == roomId && participant.IsActive)
        );

    public Task<IReadOnlyDictionary<Guid, int>> CountActiveParticipantsAsync(
        IReadOnlyCollection<Guid> roomIds,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<Guid, int>>(
            roomIds.ToDictionary(
                id => id,
                id => Participants.Count(participant => participant.RoomId == id && participant.IsActive)
            )
        );

    public Task<RoomInvitation?> GetInvitationByTokenHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(Invites.FirstOrDefault(invitation => invitation.TokenHash == tokenHash));

    public Task<IReadOnlyList<RoomInvitation>> ListInvitationsAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<RoomInvitation>>(
            Invites.Where(invitation => invitation.RoomId == roomId).ToList()
        );

    public Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> work,
        CancellationToken cancellationToken = default
    ) => work(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

internal sealed class FixedWouldYouRatherSource : IWouldYouRatherSource
{
    public static readonly IReadOnlyList<WouldYouRatherPrompt> Prompts =
    [
        new(
            "Would you rather have a real fire and no television or have a huge television and no fireplace?",
            "have a real fire and no television",
            "have a huge television and no fireplace"
        ),
        new(
            "Would you rather be able to fix any bicycle or be able to tune any piano?",
            "be able to fix any bicycle",
            "be able to tune any piano"
        ),
        new(
            "Would you rather live in a converted lighthouse or live in a converted railway station?",
            "live in a converted lighthouse",
            "live in a converted railway station"
        ),
        new(
            "Would you rather always have a good pen or always have a good torch?",
            "always have a good pen",
            "always have a good torch"
        ),
        new(
            "Would you rather go to the first showing of a film or go to its final showing in a beautiful old cinema?",
            "go to the first showing of a film",
            "go to its final showing in a beautiful old cinema"
        ),
    ];

    public Task<IReadOnlyList<WouldYouRatherPrompt>> DealAsync(
        int count,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<WouldYouRatherPrompt>>(Prompts.Take(count).ToList());
}

internal sealed class FixedTriviaSource : ITriviaSource
{
    public static readonly IReadOnlyList<TriviaQuestion> Questions =
    [
        new("What is the atomic number of Uranium?", ["235", "92", "17", "167"], 1),
        new("Which country has the Union Jack in its flag?", ["South Africa", "Canada", "New Zealand", "Hong Kong"], 2),
        new("How many sides does a hexagon have?", ["5", "6", "7", "8"], 1),
        new("What is the largest ocean on Earth?", ["Atlantic", "Indian", "Arctic", "Pacific"], 3),
        new("Which instrument has 88 keys?", ["Guitar", "Violin", "Piano", "Flute"], 2),
    ];

    public Task<IReadOnlyList<TriviaCategory>> ListCategoriesAsync(
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<TriviaCategory>>(
            [new TriviaCategory(17, "Science & Nature")]
        );

    public Task<IReadOnlyList<TriviaQuestion>> DealAsync(
        int count,
        int? categoryId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<TriviaQuestion>>(Questions.Take(count).ToList());
}
