using System.Text.Json;
using Domain.Chat;
using StackExchange.Redis;

namespace Persistence.Chat;

public class RedisRoomPresence : IRoomPresence
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IConnectionMultiplexer _redis;

    public RedisRoomPresence(IConnectionMultiplexer redis)
    {
        _redis = redis;
    }

    public async Task JoinAsync(
        string connectionId,
        string roomPublicId,
        PresenceGuest guest,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        var existing = await ReadConnectionAsync(db, connectionId);
        if (existing is not null && existing.RoomPublicId != roomPublicId)
        {
            await LeaveConnectionAsync(connectionId, cancellationToken);
        }

        var record = new PresenceConnection(
            roomPublicId,
            guest.PublicId,
            guest.Nickname,
            guest.AvatarId
        );
        await db.StringSetAsync(
            ConnectionKey(connectionId),
            JsonSerializer.Serialize(record, Json),
            PresenceLimits.ConnectionTtl
        );
        await db.SetAddAsync(RoomKey(roomPublicId), connectionId);
        await db.KeyExpireAsync(RoomKey(roomPublicId), PresenceLimits.ConnectionTtl);
    }

    public async Task RefreshAsync(
        string connectionId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        var existing = await ReadConnectionAsync(db, connectionId);
        if (existing is null)
        {
            return;
        }

        await db.KeyExpireAsync(ConnectionKey(connectionId), PresenceLimits.ConnectionTtl);
        await db.KeyExpireAsync(RoomKey(existing.RoomPublicId), PresenceLimits.ConnectionTtl);
    }

    public async Task<PresenceLeave?> LeaveConnectionAsync(
        string connectionId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        var existing = await ReadConnectionAsync(db, connectionId);
        if (existing is null)
        {
            return null;
        }

        await db.KeyDeleteAsync(ConnectionKey(connectionId));
        await db.SetRemoveAsync(RoomKey(existing.RoomPublicId), connectionId);

        var remaining = await ListConnectionIdsAsync(
            existing.RoomPublicId,
            existing.GuestPublicId,
            cancellationToken
        );
        var lastConnection = remaining.Count == 0;
        if (lastConnection)
        {
            await db.KeyDeleteAsync(TypingKey(existing.RoomPublicId, existing.GuestPublicId));
        }

        return new PresenceLeave(
            existing.RoomPublicId,
            new PresenceGuest(existing.GuestPublicId, existing.Nickname, existing.AvatarId),
            lastConnection
        );
    }

    public async Task<IReadOnlyList<string>> ListConnectionIdsAsync(
        string roomPublicId,
        string guestPublicId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var connections = await ReadRoomConnectionsAsync(roomPublicId);
        return connections
            .Where(connection => connection.GuestPublicId == guestPublicId)
            .Select(connection => connection.ConnectionId)
            .ToList();
    }

    public async Task<IReadOnlyList<string>> ListRoomConnectionIdsAsync(
        string roomPublicId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var connections = await ReadRoomConnectionsAsync(roomPublicId);
        return connections.Select(connection => connection.ConnectionId).ToList();
    }

    public async Task<IReadOnlyList<RoomConnection>> ListRoomConnectionsAsync(
        string roomPublicId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var connections = await ReadRoomConnectionsAsync(roomPublicId);
        return connections
            .Select(connection => new RoomConnection(connection.ConnectionId, connection.GuestPublicId))
            .ToList();
    }

    public async Task<IReadOnlyList<PresenceGuest>> ListAsync(
        string roomPublicId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var connections = await ReadRoomConnectionsAsync(roomPublicId);
        return connections
            .GroupBy(connection => connection.GuestPublicId)
            .Select(group =>
            {
                var first = group.First();
                return new PresenceGuest(first.GuestPublicId, first.Nickname, first.AvatarId);
            })
            .OrderBy(guest => guest.Nickname, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task SetTypingAsync(
        string roomPublicId,
        PresenceGuest guest,
        bool typing,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        var key = TypingKey(roomPublicId, guest.PublicId);
        if (!typing)
        {
            await db.KeyDeleteAsync(key);
            return;
        }

        await db.StringSetAsync(
            key,
            JsonSerializer.Serialize(guest, Json),
            MessageLimits.TypingTtl
        );
    }

    public async Task<IReadOnlyList<PresenceGuest>> ListTypingAsync(
        string roomPublicId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var present = await ListAsync(roomPublicId, cancellationToken);
        var db = _redis.GetDatabase();
        var typing = new List<PresenceGuest>();
        foreach (var guest in present)
        {
            if (await db.KeyExistsAsync(TypingKey(roomPublicId, guest.PublicId)))
            {
                typing.Add(guest);
            }
        }

        return typing;
    }

    private async Task<IReadOnlyList<StoredConnection>> ReadRoomConnectionsAsync(string roomPublicId)
    {
        var db = _redis.GetDatabase();
        var members = await db.SetMembersAsync(RoomKey(roomPublicId));
        var connections = new List<StoredConnection>();
        foreach (var member in members)
        {
            var connectionId = member.ToString();
            var record = await ReadConnectionAsync(db, connectionId);
            if (record is null)
            {
                await db.SetRemoveAsync(RoomKey(roomPublicId), member);
                continue;
            }

            connections.Add(
                new StoredConnection(
                    connectionId,
                    record.RoomPublicId,
                    record.GuestPublicId,
                    record.Nickname,
                    record.AvatarId
                )
            );
        }

        return connections;
    }

    private static async Task<PresenceConnection?> ReadConnectionAsync(
        IDatabase db,
        string connectionId
    )
    {
        var value = await db.StringGetAsync(ConnectionKey(connectionId));
        if (value.IsNullOrEmpty)
        {
            return null;
        }

        return JsonSerializer.Deserialize<PresenceConnection>(value.ToString(), Json);
    }

    private static string ConnectionKey(string connectionId) => $"huddle:presence:conn:{connectionId}";

    private static string RoomKey(string roomPublicId) => $"huddle:presence:room:{roomPublicId}";

    private static string TypingKey(string roomPublicId, string guestPublicId) =>
        $"huddle:typing:{roomPublicId}:{guestPublicId}";

    private sealed record PresenceConnection(
        string RoomPublicId,
        string GuestPublicId,
        string Nickname,
        string AvatarId
    );

    private sealed record StoredConnection(
        string ConnectionId,
        string RoomPublicId,
        string GuestPublicId,
        string Nickname,
        string AvatarId
    );
}
