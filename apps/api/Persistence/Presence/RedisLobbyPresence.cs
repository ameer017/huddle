using System.Text.Json;
using Domain.Presence;
using Microsoft.Extensions.Configuration;
using StackExchange.Redis;

namespace Persistence.Presence;

public class RedisLobbyPresence : ILobbyPresence
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IConnectionMultiplexer _redis;
    private readonly string _prefix;

    public RedisLobbyPresence(IConnectionMultiplexer redis, IConfiguration configuration)
    {
        _redis = redis;
        _prefix = string.IsNullOrWhiteSpace(configuration["Presence:RedisPrefix"])
            ? "presence"
            : configuration["Presence:RedisPrefix"]!.Trim();
    }

    private string IndexKey => $"{_prefix}:online";

    public async Task TouchAsync(
        Guid guestSessionId,
        LobbyPresenceGuest guest,
        TimeSpan ttl,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        var id = guestSessionId.ToString("D");
        await db.StringSetAsync(GuestKey(id), JsonSerializer.Serialize(guest, Json), ttl);
        await db.SetAddAsync(IndexKey, id);
    }

    public async Task LeaveAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        var id = guestSessionId.ToString("D");
        await db.KeyDeleteAsync(GuestKey(id));
        await db.SetRemoveAsync(IndexKey, id);
    }

    public async Task<IReadOnlyList<LobbyPresenceGuest>> ListAsync(
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        var ids = await db.SetMembersAsync(IndexKey);
        var guests = new List<LobbyPresenceGuest>();
        foreach (var value in ids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var id = value.ToString();
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            var payload = await db.StringGetAsync(GuestKey(id));
            if (payload.IsNullOrEmpty)
            {
                await db.SetRemoveAsync(IndexKey, id);
                continue;
            }

            var guest = JsonSerializer.Deserialize<LobbyPresenceGuest>(payload.ToString(), Json);
            if (
                guest is null
                || string.IsNullOrWhiteSpace(guest.PublicId)
                || string.IsNullOrWhiteSpace(guest.Nickname)
                || string.IsNullOrWhiteSpace(guest.AvatarId)
            )
            {
                continue;
            }

            guests.Add(guest);
            if (guests.Count >= LobbyPresenceLimits.MaxListed)
            {
                break;
            }
        }

        return guests
            .OrderBy(guest => guest.Nickname, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private string GuestKey(string guestSessionId) => $"{_prefix}:guest:{guestSessionId}";
}
