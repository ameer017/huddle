using Application.Guests.Core;
using Domain.Guests;

namespace Application.Guests.Command;

public sealed class AttestAge
{
    private readonly IGuestSessionStore _store;
    private readonly GuestSessionLookup _sessions;
    private readonly TimeProvider _clock;

    public AttestAge(
        IGuestSessionStore store,
        GuestSessionLookup sessions,
        TimeProvider clock
    )
    {
        _store = store;
        _sessions = sessions;
        _clock = clock;
    }

    public async Task<GuestProfile> ExecuteAsync(
        string? rawToken,
        CancellationToken cancellationToken = default
    )
    {
        var session = await _sessions.RequireActiveAsync(rawToken, cancellationToken);
        session.AttestAge(_clock.GetUtcNow());
        await _store.SaveChangesAsync(cancellationToken);
        return GuestSessionLookup.ToProfile(session);
    }
}
