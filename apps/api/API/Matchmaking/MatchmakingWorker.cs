using Application.Matchmaking.Command;
using Application.Matchmaking.Core;

namespace API.Matchmaking;

public sealed class MatchmakingWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly MatchmakingSettings _settings;
    private readonly ILogger<MatchmakingWorker> _logger;

    public MatchmakingWorker(
        IServiceScopeFactory scopes,
        MatchmakingSettings settings,
        ILogger<MatchmakingWorker> logger
    )
    {
        _scopes = scopes;
        _settings = settings;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_settings.WorkerEnabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var cleanup = scope.ServiceProvider.GetRequiredService<CleanupMatchmaking>();
                var matcher = scope.ServiceProvider.GetRequiredService<MatchQueues>();
                await cleanup.ExecuteAsync(stoppingToken);
                await matcher.ExecuteAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Matchmaking worker tick failed.");
            }

            try
            {
                await Task.Delay(_settings.WorkerInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }
}
