using Application.Activities.Command;
using Application.Activities.Core;

namespace API.Activities;

public sealed class ActivityWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ActivitySettings _settings;
    private readonly ILogger<ActivityWorker> _logger;

    public ActivityWorker(
        IServiceScopeFactory scopes,
        ActivitySettings settings,
        ILogger<ActivityWorker> logger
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
                var cleanup = scope.ServiceProvider.GetRequiredService<CleanupActivities>();
                var advance = scope.ServiceProvider.GetRequiredService<AdvanceActivities>();
                await cleanup.ExecuteAsync(stoppingToken);
                await advance.ExecuteAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Activity worker tick failed.");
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
