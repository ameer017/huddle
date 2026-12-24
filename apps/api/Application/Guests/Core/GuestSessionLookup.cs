using Domain.Guests;

namespace Application.Guests.Core;

public sealed class GuestSessionLookup
{
    private readonly IGuestSessionStore _store;
    private readonly IGuestTokenService _tokens;
    private readonly TimeProvider _clock;

    public GuestSessionLookup(
        IGuestSessionStore store,
        IGuestTokenService tokens,
        TimeProvider clock
    )
    {
        _store = store;
        _tokens = tokens;
        _clock = clock;
    }

    public async Task<GuestSession?> FindAsync(
        string? rawToken,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return null;
        }

        var tokenHash = _tokens.HashToken(rawToken.Trim());
        return await _store.GetByTokenHashAsync(tokenHash, cancellationToken);
    }

    public async Task<GuestSession> RequireActiveAsync(
        string? rawToken,
        CancellationToken cancellationToken = default
    )
    {
        var now = _clock.GetUtcNow();
        var session = await FindAsync(rawToken, cancellationToken);

        if (session is null)
        {
            throw new GuestSessionInactiveException();
        }

        if (session.IsActive(now))
        {
            session.Renew(now);
            await _store.SaveChangesAsync(cancellationToken);
            return session;
        }

        session.Expire(now);
        await _store.SaveChangesAsync(cancellationToken);
        throw new GuestSessionInactiveException();
    }

    public async Task<GuestSession> RequireOnboardedAsync(
        string? rawToken,
        CancellationToken cancellationToken = default
    )
    {
        var session = await RequireActiveAsync(rawToken, cancellationToken);
        if (!ToProfile(session).HasCompletedOnboarding)
        {
            throw new GuestOnboardingRequiredException();
        }

        return session;
    }

    public static GuestProfile ToProfile(GuestSession session) =>
        new(
            session.PublicId,
            session.Nickname,
            session.AvatarId,
            session.AgeAttested,
            session.AgeAttested && session.Nickname is not null && session.AvatarId is not null
        );
}
