using Application.Guests.Core;
using Application.Moderation.Core;
using Application.Rooms.Core;
using Domain.Chat;

namespace Application.Chat.Command;

public sealed class SetRoomTyping
{
    private readonly IRoomPresence _presence;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomAccess _access;
    private readonly RoomSafety _safety;
    private readonly TimeProvider _clock;

    public SetRoomTyping(
        IRoomPresence presence,
        GuestSessionLookup sessions,
        RoomAccess access,
        RoomSafety safety,
        TimeProvider clock
    )
    {
        _presence = presence;
        _sessions = sessions;
        _access = access;
        _safety = safety;
        _clock = clock;
    }

    public async Task<PresenceGuest> ExecuteAsync(
        string? rawToken,
        string publicId,
        bool typing,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var (room, membership) = await _access.RequireMembershipAsync(
            publicId,
            guest,
            cancellationToken
        );
        if (!room.IsActive(_clock.GetUtcNow()))
        {
            throw new RoomNotJoinableException();
        }

        if (
            membership.IsMuted
            || await _safety.IsHostMutedAsync(room.Id, guest.Id, cancellationToken)
        )
        {
            throw new RoomMutedException();
        }

        if (guest.Nickname is null || guest.AvatarId is null)
        {
            throw new GuestOnboardingRequiredException();
        }

        var presence = new PresenceGuest(guest.PublicId, guest.Nickname, guest.AvatarId);
        await _presence.SetTypingAsync(room.PublicId, presence, typing, cancellationToken);
        return presence;
    }
}
