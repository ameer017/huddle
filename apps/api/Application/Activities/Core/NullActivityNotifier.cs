namespace Application.Activities.Core;

public sealed class NullActivityNotifier : IActivityNotifier
{
    public Task NotifyRoomAsync(string roomPublicId, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
