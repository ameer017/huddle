using Application.Guests.Core;
using Application.Moderation.Core;
using Domain.Moderation;

namespace Application.Moderation.Queries;

public sealed class ListBlockedGuests
{
    private readonly IModerationStore _moderation;
    private readonly GuestSessionLookup _sessions;

    public ListBlockedGuests(IModerationStore moderation, GuestSessionLookup sessions)
    {
        _moderation = moderation;
        _sessions = sessions;
    }

    public async Task<IReadOnlyList<HiddenGuestView>> ExecuteAsync(
        string? rawToken,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var blocked = await _moderation.ListBlockedGuestsAsync(guest.Id, cancellationToken);
        var views = new List<HiddenGuestView>();
        foreach (var session in blocked)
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
