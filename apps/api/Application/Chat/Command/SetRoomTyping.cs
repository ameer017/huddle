using Application.Guests.Core;
using Application.Rooms.Core;
using Domain.Chat;

namespace Application.Chat.Command;

public sealed class SetRoomTyping
{
    private readonly IRoomPresence _presence;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomAccess _access;
    private readonly TimeProvider _clock;

    public SetRoomTyping(
        IRoomPresence presence,
        GuestSessionLookup sessions,
        RoomAccess access,
        TimeProvider clock
    )
    {
        _presence = presence;
        _sessions = sessions;
        _access = access;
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
        var (room, _) = await _access.RequireMembershipAsync(publicId, guest, cancellationToken);
        if (!room.IsActive(_clock.GetUtcNow()))
        {
            throw new RoomNotJoinableException();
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
