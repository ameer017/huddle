using Domain.Matchmaking;
using Microsoft.Extensions.Configuration;
using StackExchange.Redis;

namespace Persistence.Matchmaking;

public class RedisMatchLobbyPresence : IMatchLobbyPresence
{
    private readonly IConnectionMultiplexer _redis;
    private readonly string _prefix;

    public RedisMatchLobbyPresence(IConnectionMultiplexer redis, IConfiguration configuration)
    {
        _redis = redis;
        _prefix = string.IsNullOrWhiteSpace(configuration["Matchmaking:RedisPrefix"])
            ? "mm"
            : configuration["Matchmaking:RedisPrefix"]!.Trim();
    }

    private string GraceIndexKey => $"{_prefix}:grace-index";

    public async Task JoinAsync(
        string connectionId,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        await db.StringSetAsync(ConnectionKey(connectionId), guestSessionId.ToString("D"));
        await db.SetAddAsync(GuestConnectionsKey(guestSessionId), connectionId);
        await db.KeyExpireAsync(ConnectionKey(connectionId), TimeSpan.FromHours(24));
        await db.KeyExpireAsync(GuestConnectionsKey(guestSessionId), TimeSpan.FromHours(24));
        await MarkLobbyUsedAsync(guestSessionId, cancellationToken);
        await db.KeyDeleteAsync(RestKey(guestSessionId));
        await ClearGraceAsync(guestSessionId, cancellationToken);
    }

    public async Task<MatchLobbyLeave?> LeaveAsync(
        string connectionId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        var value = await db.StringGetAsync(ConnectionKey(connectionId));
        if (value.IsNullOrEmpty || !Guid.TryParse(value.ToString(), out var guestSessionId))
        {
            return null;
        }

        await db.KeyDeleteAsync(ConnectionKey(connectionId));
        await db.SetRemoveAsync(GuestConnectionsKey(guestSessionId), connectionId);
        var remaining = await db.SetLengthAsync(GuestConnectionsKey(guestSessionId));
        return new MatchLobbyLeave(guestSessionId, remaining == 0);
    }

    public async Task<bool> HasConnectionAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await _redis.GetDatabase().SetLengthAsync(GuestConnectionsKey(guestSessionId)) > 0;
    }

    public async Task StartGraceAsync(
        Guid guestSessionId,
        TimeSpan grace,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        await db.StringSetAsync(GraceKey(guestSessionId), "1", grace);
        await db.SetAddAsync(GraceIndexKey, guestSessionId.ToString("D"));
    }

    public async Task ClearGraceAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        await db.KeyDeleteAsync(GraceKey(guestSessionId));
        await db.SetRemoveAsync(GraceIndexKey, guestSessionId.ToString("D"));
    }

    public async Task<bool> HasGraceAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await _redis.GetDatabase().KeyExistsAsync(GraceKey(guestSessionId));
    }

    public async Task<IReadOnlyList<Guid>> ListGraceGuestsAsync(
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        var members = await db.SetMembersAsync(GraceIndexKey);
        var guests = new List<Guid>();
        foreach (var member in members)
        {
            if (!Guid.TryParse(member.ToString(), out var guestSessionId))
            {
                await db.SetRemoveAsync(GraceIndexKey, member);
                continue;
            }

            if (!await db.KeyExistsAsync(GraceKey(guestSessionId)))
            {
                guests.Add(guestSessionId);
            }
        }

        return guests;
    }

    public async Task MarkSeenAsync(
        Guid ticketId,
        TimeSpan ttl,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _redis.GetDatabase().StringSetAsync(SeenKey(ticketId), "1", ttl);
    }

    public async Task<bool> HasSeenAsync(
        Guid ticketId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await _redis.GetDatabase().KeyExistsAsync(SeenKey(ticketId));
    }

    public async Task MarkLobbyUsedAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _redis
            .GetDatabase()
            .StringSetAsync(LobbyUsedKey(guestSessionId), "1", TimeSpan.FromHours(24));
    }

    public async Task<bool> HasUsedLobbyAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await _redis.GetDatabase().KeyExistsAsync(LobbyUsedKey(guestSessionId));
    }

    public async Task TouchRestAsync(
        Guid guestSessionId,
        TimeSpan ttl,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _redis.GetDatabase().StringSetAsync(RestKey(guestSessionId), "1", ttl);
    }

    public async Task<bool> HasRestPresenceAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await _redis.GetDatabase().KeyExistsAsync(RestKey(guestSessionId));
    }

    private string ConnectionKey(string connectionId) => $"{_prefix}:lobby:conn:{connectionId}";

    private string GuestConnectionsKey(Guid guestSessionId) =>
        $"{_prefix}:lobby:guest:{guestSessionId:D}";

    private string GraceKey(Guid guestSessionId) => $"{_prefix}:grace:{guestSessionId:D}";

    private string SeenKey(Guid ticketId) => $"{_prefix}:seen:{ticketId:D}";

    private string LobbyUsedKey(Guid guestSessionId) => $"{_prefix}:lobby-used:{guestSessionId:D}";

    private string RestKey(Guid guestSessionId) => $"{_prefix}:rest:{guestSessionId:D}";
}
