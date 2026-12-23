using Application.Guests.Core;
using Domain.Guests;

namespace Application.Guests.Command;

public sealed class Logout
{
    private readonly IGuestSessionStore _store;
    private readonly GuestSessionLookup _sessions;
    private readonly TimeProvider _clock;

    public Logout(IGuestSessionStore store, GuestSessionLookup sessions, TimeProvider clock)
    {
        _store = store;
        _sessions = sessions;
        _clock = clock;
    }

    public async Task ExecuteAsync(
        string? rawToken,
        CancellationToken cancellationToken = default
    )
    {
        var session = await _sessions.FindAsync(rawToken, cancellationToken);
        if (session is null)
        {
            return;
        }

        session.Revoke(_clock.GetUtcNow());
        await _store.SaveChangesAsync(cancellationToken);
    }
}
