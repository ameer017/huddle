using System.Text.Json;
using Domain.Matchmaking;
using Microsoft.Extensions.Configuration;
using StackExchange.Redis;

namespace Persistence.Matchmaking;

public class RedisMatchQueue : IMatchQueue
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IConnectionMultiplexer _redis;
    private readonly string _prefix;

    public RedisMatchQueue(IConnectionMultiplexer redis, IConfiguration configuration)
    {
        _redis = redis;
        _prefix = string.IsNullOrWhiteSpace(configuration["Matchmaking:RedisPrefix"])
            ? "mm"
            : configuration["Matchmaking:RedisPrefix"]!.Trim();
    }

    private string QueuesKey => $"{_prefix}:queues";

    public async Task<Guid?> GetGuestTicketIdAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var value = await _redis.GetDatabase().StringGetAsync(GuestKey(guestSessionId));
        return value.IsNullOrEmpty || !Guid.TryParse(value.ToString(), out var ticketId)
            ? null
            : ticketId;
    }

    public async Task<Guid> EnqueueAsync(
        MatchQueueEntry entry,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        var ttl = entry.ExpiresAt - DateTimeOffset.UtcNow;
        if (ttl < TimeSpan.FromSeconds(1))
        {
            ttl = TimeSpan.FromSeconds(1);
        }

        var result = await db.ScriptEvaluateAsync(
            EnqueueScript,
            [
                GuestKey(entry.GuestSessionId),
                QueueRedisKey(entry.QueueKey),
                TicketKey(entry.TicketId),
                QueuesKey,
            ],
            [
                entry.TicketId.ToString(),
                JsonSerializer.Serialize(entry, Json),
                entry.EnqueuedAt.ToUnixTimeMilliseconds(),
                (int)Math.Ceiling(ttl.TotalSeconds),
                entry.QueueKey,
            ]
        );

        return Guid.Parse(result.ToString()!);
    }

    public async Task RemoveAsync(
        MatchQueueEntry entry,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        await db.ScriptEvaluateAsync(
            RemoveScript,
            [GuestKey(entry.GuestSessionId), QueueRedisKey(entry.QueueKey), TicketKey(entry.TicketId)],
            [entry.TicketId.ToString()]
        );
    }

    public async Task<IReadOnlyList<string>> ListQueueKeysAsync(
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var members = await _redis.GetDatabase().SetMembersAsync(QueuesKey);
        return members.Select(member => member.ToString()).Where(key => key.Length > 0).ToList();
    }

    public async Task<IReadOnlyList<MatchQueueEntry>> ListAsync(
        string queueKey,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        var ids = await db.SortedSetRangeByRankAsync(QueueRedisKey(queueKey));
        var entries = new List<MatchQueueEntry>();
        foreach (var id in ids)
        {
            var payload = await db.StringGetAsync(TicketKey(id.ToString()));
            if (payload.IsNullOrEmpty)
            {
                await db.SortedSetRemoveAsync(QueueRedisKey(queueKey), id);
                continue;
            }

            var entry = JsonSerializer.Deserialize<MatchQueueEntry>(payload.ToString(), Json);
            if (entry is not null)
            {
                entries.Add(entry);
            }
        }

        return entries;
    }

    public async Task<IMatchQueueLock?> TryLockAsync(
        string queueKey,
        TimeSpan ttl,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var token = Guid.NewGuid().ToString("N");
        var acquired = await _redis
            .GetDatabase()
            .LockTakeAsync(LockKey(queueKey), token, ttl);
        return acquired ? new RedisMatchQueueLock(_redis, queueKey, LockKey(queueKey), token) : null;
    }

    private string GuestKey(Guid guestSessionId) => $"{_prefix}:guest:{guestSessionId:D}";

    private string TicketKey(Guid ticketId) => $"{_prefix}:ticket:{ticketId:D}";

    private string TicketKey(string ticketId) => $"{_prefix}:ticket:{ticketId}";

    private string QueueRedisKey(string queueKey) => $"{_prefix}:queue:{queueKey}";

    private string LockKey(string queueKey) => $"{_prefix}:lock:{queueKey}";

    private const string EnqueueScript = """
        local existing = redis.call('GET', KEYS[1])
        if existing then
          return existing
        end
        redis.call('SET', KEYS[1], ARGV[1], 'EX', ARGV[4])
        redis.call('SET', KEYS[3], ARGV[2], 'EX', ARGV[4])
        redis.call('ZADD', KEYS[2], ARGV[3], ARGV[1])
        redis.call('SADD', KEYS[4], ARGV[5])
        redis.call('EXPIRE', KEYS[2], tonumber(ARGV[4]) + 60)
        return ARGV[1]
        """;

    private const string RemoveScript = """
        redis.call('ZREM', KEYS[2], ARGV[1])
        redis.call('DEL', KEYS[3])
        local current = redis.call('GET', KEYS[1])
        if current == ARGV[1] then
          redis.call('DEL', KEYS[1])
        end
        return 1
        """;

    private sealed class RedisMatchQueueLock : IMatchQueueLock
    {
        private readonly IConnectionMultiplexer _redis;
        private readonly string _lockKey;
        private readonly string _token;
        private bool _disposed;

        public RedisMatchQueueLock(
            IConnectionMultiplexer redis,
            string queueKey,
            string lockKey,
            string token
        )
        {
            _redis = redis;
            QueueKey = queueKey;
            _lockKey = lockKey;
            _token = token;
        }

        public string QueueKey { get; }

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            await _redis.GetDatabase().LockReleaseAsync(_lockKey, _token);
        }
    }
}
