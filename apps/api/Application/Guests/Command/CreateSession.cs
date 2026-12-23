using Application.Guests.Core;
using Domain.Guests;

namespace Application.Guests.Command;

public sealed class CreateSession
{
    private readonly IGuestSessionStore _store;
    private readonly IGuestTokenService _tokens;
    private readonly GuestSessionLookup _sessions;
    private readonly TimeProvider _clock;

    public CreateSession(
        IGuestSessionStore store,
        IGuestTokenService tokens,
        GuestSessionLookup sessions,
        TimeProvider clock
    )
    {
        _store = store;
        _tokens = tokens;
        _sessions = sessions;
        _clock = clock;
    }

    public async Task<GuestSessionIssue> ExecuteAsync(
        string? rawToken,
        CancellationToken cancellationToken = default
    )
    {
        var now = _clock.GetUtcNow();
        var existing = await _sessions.FindAsync(rawToken, cancellationToken);

        if (existing is not null && existing.IsActive(now))
        {
            existing.Renew(now);
            await _store.SaveChangesAsync(cancellationToken);
            return new GuestSessionIssue(GuestSessionLookup.ToProfile(existing), null);
        }

        if (existing is not null)
        {
            existing.Expire(now);
            await _store.SaveChangesAsync(cancellationToken);
        }

        var createdToken = _tokens.CreateToken();
        var session = new GuestSession(
            now,
            Guid.NewGuid(),
            _tokens.CreatePublicId(),
            _tokens.HashToken(createdToken)
        );

        await _store.AddAsync(session, cancellationToken);
        await _store.SaveChangesAsync(cancellationToken);
        return new GuestSessionIssue(GuestSessionLookup.ToProfile(session), createdToken);
    }
}
