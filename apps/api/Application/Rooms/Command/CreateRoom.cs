using Application.Guests.Core;
using Application.Rooms.Core;
using Domain.Rooms;

namespace Application.Rooms.Command;

public sealed class CreateRoom
{
    private readonly IRoomStore _rooms;
    private readonly GuestSessionLookup _sessions;
    private readonly IRoomTokenService _tokens;
    private readonly TimeProvider _clock;

    public CreateRoom(
        IRoomStore rooms,
        GuestSessionLookup sessions,
        IRoomTokenService tokens,
        TimeProvider clock
    )
    {
        _rooms = rooms;
        _sessions = sessions;
        _tokens = tokens;
        _clock = clock;
    }

    public async Task<CreatedRoom> ExecuteAsync(
        string? rawToken,
        CreateRoomRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        if (request is null)
        {
            throw new ArgumentException("Room details are required.", nameof(request));
        }

        var type = RoomMapper.ParseType(request.Type);
        var capacity = request.Capacity ?? RoomLimits.DefaultCapacity(type);
        var now = _clock.GetUtcNow();
        var room = new Room(
            now,
            Guid.NewGuid(),
            _tokens.CreatePublicId(),
            type,
            request.Title,
            capacity,
            guest.Id
        );
        var host = new RoomParticipant(now, Guid.NewGuid(), room.Id, guest.Id, RoomRole.Host);

        string? invitationToken = null;
        await _rooms.ExecuteInTransactionAsync(
            async ct =>
            {
                await _rooms.AddRoomAsync(room, ct);
                await _rooms.AddParticipantAsync(host, ct);

                if (type == RoomType.Private)
                {
                    invitationToken = _tokens.CreateInvitationToken();
                    var invitation = new RoomInvitation(
                        Guid.NewGuid(),
                        room.Id,
                        _tokens.HashToken(invitationToken),
                        guest.Id,
                        room.ExpiresAt
                    );
                    await _rooms.AddInvitationAsync(invitation, ct);
                }

                await _rooms.SaveChangesAsync(ct);
            },
            cancellationToken
        );

        return CreatedRoom.From(RoomMapper.ToSummary(room, 1), invitationToken);
    }
}
