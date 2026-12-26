using Application.Guests.Core;
using Domain.Presence;

namespace Application.Presence.Command;

public sealed class HeartbeatLobbyPresence
{
    private readonly GuestSessionLookup _guests;
    private readonly ILobbyPresence _presence;

    public HeartbeatLobbyPresence(GuestSessionLookup guests, ILobbyPresence presence)
    {
        _guests = guests;
        _presence = presence;
    }

    public async Task ExecuteAsync(string? rawToken, CancellationToken cancellationToken = default)
    {
        var guest = await _guests.RequireOnboardedAsync(rawToken, cancellationToken);
        if (string.IsNullOrWhiteSpace(guest.Nickname) || string.IsNullOrWhiteSpace(guest.AvatarId))
        {
            return;
        }

        await _presence.TouchAsync(
            guest.Id,
            new LobbyPresenceGuest(guest.PublicId, guest.Nickname, guest.AvatarId),
            LobbyPresenceLimits.Ttl,
            cancellationToken
        );
    }
}
