using Application.Guests.Core;
using Domain.Presence;

namespace Application.Presence.Queries;

public sealed class ListLobbyPresence
{
    private readonly GuestSessionLookup _guests;
    private readonly ILobbyPresence _presence;

    public ListLobbyPresence(GuestSessionLookup guests, ILobbyPresence presence)
    {
        _guests = guests;
        _presence = presence;
    }

    public async Task<IReadOnlyList<LobbyPresenceGuest>> ExecuteAsync(
        string? rawToken,
        CancellationToken cancellationToken = default
    )
    {
        await _guests.RequireOnboardedAsync(rawToken, cancellationToken);
        return await _presence.ListAsync(cancellationToken);
    }
}
