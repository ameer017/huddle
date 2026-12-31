using Application.Activities.Command;
using Application.Guests.Core;
using Application.Matchmaking.Core;
using Application.Moderation.Core;
using Application.Rooms.Command;
using Application.Tests.Activities;
using Application.Tests.Moderation;
using Application.Rooms.Core;
using Application.Rooms.Queries;
using Application.Tests.Matchmaking;
using Domain.Guests;
using Domain.Rooms;

namespace Application.Tests.Rooms;

public class RoomServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Create_private_room_returns_the_invitation_token_once()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");

        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Pax and friends", "private", 8)
        );
        var loaded = await harness.GetRoom.ExecuteAsync(host.RawToken, created.PublicId);

        Assert.StartsWith("rm_", created.PublicId);
        Assert.Equal("private", created.Type);
        Assert.False(string.IsNullOrWhiteSpace(created.InvitationToken));
        Assert.Equal(created.PublicId, loaded.PublicId);
        Assert.DoesNotContain(created.InvitationToken, loaded.PublicId);
        Assert.Equal(
            harness.Tokens.HashToken(created.InvitationToken!),
            Assert.Single(harness.Rooms.Invitations).TokenHash
        );
    }

    [Fact]
    public async Task List_public_rooms_hides_private_rooms()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Pax and friends", "private", 8)
        );

        var listed = await harness.ListPublicRooms.ExecuteAsync(host.RawToken);

        Assert.Equal("Late night hangout", Assert.Single(listed).Title);
    }

    [Fact]
    public async Task List_my_rooms_includes_private_membership()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Pax and friends", "private", 8)
        );
        await harness.JoinInvitation.ExecuteAsync(guest.RawToken, created.InvitationToken!);

        var hostRooms = await harness.ListMyRooms.ExecuteAsync(host.RawToken);
        var guestRooms = await harness.ListMyRooms.ExecuteAsync(guest.RawToken);
        var stranger = await harness.OnboardAsync("Nell", "cat");
        var strangerRooms = await harness.ListMyRooms.ExecuteAsync(stranger.RawToken);

        Assert.Equal(2, hostRooms.Count);
        Assert.Contains(hostRooms, room => room.PublicId == created.PublicId);
        Assert.Equal(created.PublicId, Assert.Single(guestRooms).PublicId);
        Assert.Empty(strangerRooms);
    }

    [Fact]
    public async Task Reissue_invitation_revokes_the_previous_token()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Pax and friends", "private", 8)
        );

        var reissued = await harness.ReissueInvitation.ExecuteAsync(host.RawToken, created.PublicId);
        await Assert.ThrowsAsync<RoomNotFoundException>(() =>
            harness.JoinInvitation.ExecuteAsync(guest.RawToken, created.InvitationToken!)
        );
        var joined = await harness.JoinInvitation.ExecuteAsync(
            guest.RawToken,
            reissued.InvitationToken!
        );

        Assert.False(string.IsNullOrWhiteSpace(reissued.InvitationToken));
        Assert.NotEqual(created.InvitationToken, reissued.InvitationToken);
        Assert.Equal(2, joined.Occupancy);
        Assert.Equal(2, harness.Rooms.Invitations.Count);
        Assert.NotNull(harness.Rooms.Invitations[0].RevokedAt);
    }

    [Fact]
    public async Task Get_private_room_rejects_a_non_member()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var stranger = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Pax and friends", "private", 8)
        );

        await Assert.ThrowsAsync<RoomNotFoundException>(() =>
            harness.GetRoom.ExecuteAsync(stranger.RawToken, created.PublicId)
        );
    }

    [Fact]
    public async Task Join_public_id_cannot_enter_a_private_room()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var stranger = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Pax and friends", "private", 8)
        );

        await Assert.ThrowsAsync<RoomNotFoundException>(() =>
            harness.JoinPublicRoom.ExecuteAsync(stranger.RawToken, created.PublicId)
        );
    }

    [Fact]
    public async Task Join_invitation_admits_a_guest_with_a_valid_token()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Pax and friends", "private", 8)
        );

        var joined = await harness.JoinInvitation.ExecuteAsync(
            guest.RawToken,
            created.InvitationToken!
        );
        var visible = await harness.GetRoom.ExecuteAsync(guest.RawToken, created.PublicId);

        Assert.Equal(2, joined.Occupancy);
        Assert.Equal(created.PublicId, visible.PublicId);
    }

    [Fact]
    public async Task Join_rejects_a_full_room()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var first = await harness.OnboardAsync("Rio", "bear");
        var second = await harness.OnboardAsync("Nell", "cat");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Small hangout", "public", 2)
        );
        await harness.JoinPublicRoom.ExecuteAsync(first.RawToken, created.PublicId);

        await Assert.ThrowsAsync<RoomFullException>(() =>
            harness.JoinPublicRoom.ExecuteAsync(second.RawToken, created.PublicId)
        );
    }

    [Fact]
    public async Task Close_rejects_a_member_who_is_not_the_host()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Pax and friends", "private", 8)
        );
        await harness.JoinInvitation.ExecuteAsync(guest.RawToken, created.InvitationToken!);

        await Assert.ThrowsAsync<RoomAccessDeniedException>(() =>
            harness.CloseRoom.ExecuteAsync(guest.RawToken, created.PublicId)
        );
    }

    [Fact]
    public async Task Room_operations_require_completed_onboarding()
    {
        var harness = CreateHarness();
        var session = await harness.CreateSessionAsync();

        await Assert.ThrowsAsync<GuestOnboardingRequiredException>(() =>
            harness.ListPublicRooms.ExecuteAsync(session.RawToken)
        );
    }

    private static RoomHarness CreateHarness()
    {
        var guests = new InMemoryGuestSessionStore();
        var rooms = new InMemoryRoomStore();
        var guestTokens = new GuestTokenService();
        var roomTokens = new RoomTokenService();
        var clock = new FixedTimeProvider(Now);
        var lookup = new GuestSessionLookup(guests, guestTokens, clock);
        var access = new RoomAccess(rooms, clock);
        var moderation = new InMemoryModerationStore();
        var safety = new RoomSafety(moderation, guests, rooms);
        var audit = new AuditWriter(moderation, clock);
        var membership = new RoomMembership(rooms, safety, clock);
        return new RoomHarness(
            guests,
            rooms,
            roomTokens,
            new Application.Guests.Command.CreateSession(guests, guestTokens, lookup, clock),
            new Application.Guests.Command.AttestAge(guests, lookup, clock),
            new Application.Guests.Command.UpdateProfile(guests, lookup, clock),
            new CreateRoom(rooms, lookup, roomTokens, clock),
            new JoinPublicRoom(rooms, lookup, access, membership),
            new JoinInvitation(rooms, lookup, roomTokens, membership, clock),
            new CloseRoom(
                rooms,
                moderation,
                lookup,
                access,
                new AbandonActivity(new UnusedActivitySessionStore(), rooms, clock),
                audit,
                clock
            ),
            new ListPublicRooms(rooms, lookup, clock),
            new ListMyRooms(rooms, lookup, clock),
            new ReissueInvitation(rooms, moderation, lookup, access, roomTokens, audit, clock),
            new GetRoom(
                rooms,
                lookup,
                access,
                new AcceptMatch(new UnusedMatchmakingStore(), new UnusedMatchLobby(), new MatchmakingSettings())
            )
        );
    }

    private sealed class RoomHarness
    {
        public RoomHarness(
            InMemoryGuestSessionStore guests,
            InMemoryRoomStore rooms,
            RoomTokenService tokens,
            Application.Guests.Command.CreateSession createSession,
            Application.Guests.Command.AttestAge attestAge,
            Application.Guests.Command.UpdateProfile updateProfile,
            CreateRoom createRoom,
            JoinPublicRoom joinPublicRoom,
            JoinInvitation joinInvitation,
            CloseRoom closeRoom,
            ListPublicRooms listPublicRooms,
            ListMyRooms listMyRooms,
            ReissueInvitation reissueInvitation,
            GetRoom getRoom
        )
        {
            Guests = guests;
            Rooms = rooms;
            Tokens = tokens;
            CreateSession = createSession;
            AttestAge = attestAge;
            UpdateProfile = updateProfile;
            CreateRoom = createRoom;
            JoinPublicRoom = joinPublicRoom;
            JoinInvitation = joinInvitation;
            CloseRoom = closeRoom;
            ListPublicRooms = listPublicRooms;
            ListMyRooms = listMyRooms;
            ReissueInvitation = reissueInvitation;
            GetRoom = getRoom;
        }

        public InMemoryGuestSessionStore Guests { get; }
        public InMemoryRoomStore Rooms { get; }
        public RoomTokenService Tokens { get; }
        public Application.Guests.Command.CreateSession CreateSession { get; }
        public Application.Guests.Command.AttestAge AttestAge { get; }
        public Application.Guests.Command.UpdateProfile UpdateProfile { get; }
        public CreateRoom CreateRoom { get; }
        public JoinPublicRoom JoinPublicRoom { get; }
        public JoinInvitation JoinInvitation { get; }
        public CloseRoom CloseRoom { get; }
        public ListPublicRooms ListPublicRooms { get; }
        public ListMyRooms ListMyRooms { get; }
        public ReissueInvitation ReissueInvitation { get; }
        public GetRoom GetRoom { get; }

        public async Task<Application.Guests.Core.GuestSessionIssue> CreateSessionAsync() =>
            await CreateSession.ExecuteAsync(null);

        public async Task<Application.Guests.Core.GuestSessionIssue> OnboardAsync(
            string nickname,
            string avatarId
        )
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

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now)
        {
            _now = now;
        }

        public override DateTimeOffset GetUtcNow() => _now;
    }

    private sealed class InMemoryGuestSessionStore : IGuestSessionStore
    {
        public List<GuestSession> Sessions { get; } = [];

        public Task<GuestSession?> GetByTokenHashAsync(
            string tokenHash,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult(Sessions.FirstOrDefault(session => session.TokenHash == tokenHash));

        public Task<GuestSession?> GetByPublicIdAsync(
            string publicId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult(Sessions.FirstOrDefault(session => session.PublicId == publicId));

        public Task<GuestSession?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(Sessions.FirstOrDefault(session => session.Id == id));

        public Task AddAsync(
            GuestSession session,
            CancellationToken cancellationToken = default
        )
        {
            Sessions.Add(session);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class InMemoryRoomStore : IRoomStore
    {
        public List<Room> Rooms { get; } = [];
        public List<RoomParticipant> Participants { get; } = [];
        public List<RoomInvitation> Invites { get; } = [];

        public List<RoomInvitation> Invitations => Invites;

        public Task<Room?> GetByPublicIdAsync(
            string publicId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(Rooms.FirstOrDefault(room => room.PublicId == publicId));

        public Task<Room?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Rooms.FirstOrDefault(room => room.Id == id));

        public Task<IReadOnlyList<Room>> ListActivePublicAsync(
            DateTimeOffset now,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyList<Room>>(
                Rooms
                    .Where(room =>
                        room.Type == RoomType.Public
                        && room.Status == RoomStatus.Active
                        && room.ExpiresAt > now
                    )
                    .OrderByDescending(room => room.CreatedAt)
                    .ToList()
            );

        public Task<IReadOnlyList<Room>> ListActiveForGuestAsync(
            Guid guestSessionId,
            DateTimeOffset now,
            CancellationToken cancellationToken = default
        )
        {
            var roomIds = Participants
                .Where(participant =>
                    participant.GuestSessionId == guestSessionId && participant.IsActive
                )
                .Select(participant => participant.RoomId)
                .ToHashSet();
            return Task.FromResult<IReadOnlyList<Room>>(
                Rooms
                    .Where(room =>
                        roomIds.Contains(room.Id)
                        && room.Status == RoomStatus.Active
                        && room.ExpiresAt > now
                    )
                    .OrderByDescending(room => room.CreatedAt)
                    .ToList()
            );
        }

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
                Participants
                    .Where(participant => participant.RoomId == roomId && participant.IsActive)
                    .OrderBy(participant => participant.JoinedAt)
                    .ToList()
            );

        public Task<int> CountActiveParticipantsAsync(
            Guid roomId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult(
                Participants.Count(participant =>
                    participant.RoomId == roomId && participant.IsActive
                )
            );

        public Task<IReadOnlyDictionary<Guid, int>> CountActiveParticipantsAsync(
            IReadOnlyCollection<Guid> roomIds,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyDictionary<Guid, int>>(
                roomIds.ToDictionary(
                    id => id,
                    id =>
                        Participants.Count(participant =>
                            participant.RoomId == id && participant.IsActive
                        )
                )
            );

        public Task<RoomInvitation?> GetInvitationByTokenHashAsync(
            string tokenHash,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult(Invites.FirstOrDefault(invitation => invitation.TokenHash == tokenHash));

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
}
