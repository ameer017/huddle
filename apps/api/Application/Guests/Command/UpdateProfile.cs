using Application.Guests.Core;
using Domain.Guests;

namespace Application.Guests.Command;

public sealed class UpdateProfile
{
    private readonly IGuestSessionStore _store;
    private readonly GuestSessionLookup _sessions;
    private readonly TimeProvider _clock;

    public UpdateProfile(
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
        GuestProfileUpdate update,
        CancellationToken cancellationToken = default
    )
    {
        var session = await _sessions.RequireActiveAsync(rawToken, cancellationToken);
        if (!session.AgeAttested)
        {
            throw new GuestAgeNotAttestedException();
        }

        session.Onboard(_clock.GetUtcNow(), update.Nickname, update.AvatarId);
        await _store.SaveChangesAsync(cancellationToken);
        return GuestSessionLookup.ToProfile(session);
    }
}
