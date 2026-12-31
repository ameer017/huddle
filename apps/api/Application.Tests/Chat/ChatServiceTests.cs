using Application.Chat.Command;
using Application.Chat.Core;
using Application.Chat.Queries;
using Application.Guests.Core;
using Application.Matchmaking.Core;
using Application.Moderation.Core;
using Application.Tests.Matchmaking;
using Application.Tests.Moderation;
using Application.Rooms.Command;
using Application.Rooms.Core;
using Domain.Chat;
using Domain.Guests;
using Domain.Rooms;

namespace Application.Tests.Chat;

public class ChatServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Send_rejects_a_non_member()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var stranger = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );

        await Assert.ThrowsAsync<RoomNotFoundException>(() =>
            harness.Send.ExecuteAsync(stranger.RawToken, created.PublicId, "hello")
        );
        await Assert.ThrowsAsync<RoomNotFoundException>(() =>
            harness.Snapshot.ExecuteAsync(stranger.RawToken, created.PublicId)
        );
    }

    [Fact]
    public async Task Send_persists_the_server_guest_and_timestamp()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );

        var sent = await harness.Send.ExecuteAsync(host.RawToken, created.PublicId, "  hello  ");
        var snapshot = await harness.Snapshot.ExecuteAsync(host.RawToken, created.PublicId);

        Assert.Equal("hello", sent.Body);
        Assert.Equal(Now, sent.CreatedAt);
        Assert.StartsWith("gst_", sent.SenderPublicId);
        Assert.Equal("Maple", sent.Nickname);
        Assert.Equal("hello", Assert.Single(snapshot.Messages).Body);
        Assert.Contains(snapshot.Participants, participant => participant.Nickname == "Maple");
    }

    [Fact]
    public async Task Send_rejects_a_message_over_500_characters()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );

        await Assert.ThrowsAsync<ArgumentException>(() =>
            harness.Send.ExecuteAsync(host.RawToken, created.PublicId, new string('a', 501))
        );
    }

    private static ChatHarness CreateHarness()
    {
        var guests = new InMemoryGuestSessionStore();
        var rooms = new InMemoryRoomStore();
        var messages = new InMemoryMessageStore();
        var presence = new InMemoryRoomPresence();
        var guestTokens = new GuestTokenService();
        var roomTokens = new RoomTokenService();
        var clock = new FixedTimeProvider(Now);
        var lookup = new GuestSessionLookup(guests, guestTokens, clock);
        var access = new RoomAccess(rooms, clock);
        var history = new ChatHistory(messages, guests);
        var moderation = new InMemoryModerationStore();
        var safety = new RoomSafety(moderation, guests, rooms);
        return new ChatHarness(
            new Application.Guests.Command.CreateSession(guests, guestTokens, lookup, clock),
            new Application.Guests.Command.AttestAge(guests, lookup, clock),
            new Application.Guests.Command.UpdateProfile(guests, lookup, clock),
            new CreateRoom(rooms, lookup, roomTokens, clock),
            new SendRoomMessage(messages, lookup, access, safety, clock),
            new GetRoomSnapshot(
                rooms,
                guests,
                presence,
                lookup,
                access,
                history,
                new AcceptMatch(new UnusedMatchmakingStore(), new UnusedMatchLobby(), new MatchmakingSettings()),
                safety,
                clock
            )
        );
    }

    private sealed class ChatHarness
    {
        public ChatHarness(
            Application.Guests.Command.CreateSession createSession,
            Application.Guests.Command.AttestAge attestAge,
            Application.Guests.Command.UpdateProfile updateProfile,
            CreateRoom createRoom,
            SendRoomMessage send,
            GetRoomSnapshot snapshot
        )
        {
            CreateSession = createSession;
            AttestAge = attestAge;
            UpdateProfile = updateProfile;
            CreateRoom = createRoom;
            Send = send;
            Snapshot = snapshot;
        }

        public Application.Guests.Command.CreateSession CreateSession { get; }
        public Application.Guests.Command.AttestAge AttestAge { get; }
        public Application.Guests.Command.UpdateProfile UpdateProfile { get; }
        public CreateRoom CreateRoom { get; }
        public SendRoomMessage Send { get; }
        public GetRoomSnapshot Snapshot { get; }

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

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now)
        {
            _now = now;
        }

        public override DateTimeOffset GetUtcNow() => _now;
    }

    private sealed class InMemoryMessageStore : IMessageStore
    {
        private readonly List<Message> _messages = [];

        public Task AddAsync(Message message, CancellationToken cancellationToken = default)
        {
            _messages.Add(message);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Message>> ListByRoomAsync(
            Guid roomId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyList<Message>>(
                _messages.Where(message => message.RoomId == roomId).ToList()
            );

        public Task RemoveAsync(
            IReadOnlyList<Message> messages,
            CancellationToken cancellationToken = default
        )
        {
            foreach (var message in messages)
            {
                _messages.Remove(message);
            }

            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class InMemoryRoomPresence : IRoomPresence
    {
        public Task JoinAsync(
            string connectionId,
            string roomPublicId,
            PresenceGuest guest,
            CancellationToken cancellationToken = default
        ) => Task.CompletedTask;

        public Task RefreshAsync(
            string connectionId,
            CancellationToken cancellationToken = default
        ) => Task.CompletedTask;

        public Task<PresenceLeave?> LeaveConnectionAsync(
            string connectionId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<PresenceLeave?>(null);

        public Task<IReadOnlyList<string>> ListConnectionIdsAsync(
            string roomPublicId,
            string guestPublicId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<string>>([]);

        public Task<IReadOnlyList<string>> ListRoomConnectionIdsAsync(
            string roomPublicId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<string>>([]);

        public Task<IReadOnlyList<RoomConnection>> ListRoomConnectionsAsync(
            string roomPublicId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<RoomConnection>>([]);

        public Task<IReadOnlyList<PresenceGuest>> ListAsync(
            string roomPublicId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<PresenceGuest>>([]);

        public Task SetTypingAsync(
            string roomPublicId,
            PresenceGuest guest,
            bool typing,
            CancellationToken cancellationToken = default
        ) => Task.CompletedTask;

        public Task<IReadOnlyList<PresenceGuest>> ListTypingAsync(
            string roomPublicId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<PresenceGuest>>([]);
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

        public Task AddAsync(GuestSession session, CancellationToken cancellationToken = default)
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
