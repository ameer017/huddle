using Application.Guests.Core;
using Application.Moderation.Core;
using Application.Rooms.Core;
using Domain.Moderation;

namespace Application.Moderation.Queries;

public sealed class ListMutedGuests
{
    private readonly IModerationStore _moderation;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomAccess _access;

    public ListMutedGuests(
        IModerationStore moderation,
        GuestSessionLookup sessions,
        RoomAccess access
    )
    {
        _moderation = moderation;
        _sessions = sessions;
        _access = access;
    }

    public async Task<IReadOnlyList<HiddenGuestView>> ExecuteAsync(
        string? rawToken,
        string? roomPublicId,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var (room, _) = await _access.RequireMembershipAsync(
            roomPublicId ?? string.Empty,
            guest,
            cancellationToken
        );
        var muted = await _moderation.ListMutedGuestsAsync(room.Id, guest.Id, cancellationToken);
        var views = new List<HiddenGuestView>();
        foreach (var session in muted)
        {
            if (session.Nickname is null || session.AvatarId is null)
            {
                continue;
            }

            views.Add(new HiddenGuestView(session.PublicId, session.Nickname, session.AvatarId));
        }

        return views;
    }
}
