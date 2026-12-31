using Application.Moderation.Core;
using Domain.Rooms;

namespace Application.Rooms.Core;

public sealed class RoomMembership
{
    private readonly IRoomStore _rooms;
    private readonly RoomSafety _safety;
    private readonly TimeProvider _clock;

    public RoomMembership(IRoomStore rooms, RoomSafety safety, TimeProvider clock)
    {
        _rooms = rooms;
        _safety = safety;
        _clock = clock;
    }

    public async Task<RoomSummary> JoinAsync(
        Room room,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await _rooms.GetActiveParticipantAsync(
            room.Id,
            guestSessionId,
            cancellationToken
        );
        var occupancy = await _rooms.CountActiveParticipantsAsync(room.Id, cancellationToken);
        if (existing is not null)
        {
            return RoomMapper.ToSummary(room, occupancy);
        }

        await _safety.EnsureNotBannedAsync(room.Id, guestSessionId, cancellationToken);

        var now = _clock.GetUtcNow();
        try
        {
            room.EnsureJoinable(now, occupancy);
        }
        catch (InvalidOperationException exception) when (exception.Message == "Room is full.")
        {
            throw new RoomFullException();
        }
        catch (InvalidOperationException)
        {
            throw new RoomNotJoinableException();
        }

        var participant = new RoomParticipant(
            now,
            Guid.NewGuid(),
            room.Id,
            guestSessionId,
            RoomRole.Member
        );
        if (await _safety.IsHostMutedAsync(room.Id, guestSessionId, cancellationToken))
        {
            participant.Mute();
        }

        await _rooms.AddParticipantAsync(participant, cancellationToken);
        room.Touch();
        await _rooms.SaveChangesAsync(cancellationToken);
        return RoomMapper.ToSummary(room, occupancy + 1);
    }
}
