using System.Collections.Concurrent;
using Domain.Chat;

namespace API.Chat;

public sealed class RoomPresenceHeartbeat : BackgroundService
{
    private readonly IRoomPresence _presence;
    private readonly ConcurrentDictionary<string, byte> _connections = new();

    public RoomPresenceHeartbeat(IRoomPresence presence)
    {
        _presence = presence;
    }

    public void Track(string connectionId) => _connections[connectionId] = 0;

    public void Untrack(string connectionId) => _connections.TryRemove(connectionId, out _);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PresenceLimits.RefreshInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            foreach (var connectionId in _connections.Keys)
            {
                try
                {
                    await _presence.RefreshAsync(connectionId, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception)
                {
                    // Keep refreshing the other live sockets.
                }
            }
        }
    }
}
