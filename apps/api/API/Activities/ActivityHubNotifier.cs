using Application.Activities.Core;
using Application.Activities.Queries;
using Microsoft.AspNetCore.SignalR;

namespace API.Activities;

public sealed class ActivityHubNotifier : IActivityNotifier
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IHubContext<ActivityHub> _hub;

    public ActivityHubNotifier(IServiceScopeFactory scopes, IHubContext<ActivityHub> hub)
    {
        _scopes = scopes;
        _hub = hub;
    }

    public async Task NotifyRoomAsync(
        string roomPublicId,
        CancellationToken cancellationToken = default
    )
    {
        using var scope = _scopes.CreateScope();
        var snapshot = scope.ServiceProvider.GetRequiredService<GetActivitySnapshot>();
        var views = await snapshot.ForRoomAsync(roomPublicId, cancellationToken);
        foreach (var (guest, view) in views)
        {
            await _hub
                .Clients.Group(ActivityHub.GuestGroup(roomPublicId, guest.PublicId))
                .SendAsync("ActivityState", view, cancellationToken);
        }
    }
}
