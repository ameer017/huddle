using Application.Guests.Core;

namespace Application.Guests.Queries;

public sealed class GetCurrent
{
    private readonly GuestSessionLookup _sessions;

    public GetCurrent(GuestSessionLookup sessions)
    {
        _sessions = sessions;
    }

    public async Task<GuestProfile> ExecuteAsync(
        string? rawToken,
        CancellationToken cancellationToken = default
    )
    {
        var session = await _sessions.RequireActiveAsync(rawToken, cancellationToken);
        return GuestSessionLookup.ToProfile(session);
    }
}
