namespace Application.Activities.Core;

public interface IActivityNotifier
{
    Task NotifyRoomAsync(string roomPublicId, CancellationToken cancellationToken = default);
}
