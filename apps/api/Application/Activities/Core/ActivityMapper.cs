using Domain.Activities;

namespace Application.Activities.Core;

public static class ActivityMapper
{
    public static string ToApiValue(ActivitySessionStatus status) =>
        status switch
        {
            ActivitySessionStatus.Pending => "pending",
            ActivitySessionStatus.InProgress => "in_progress",
            ActivitySessionStatus.Revealing => "revealing",
            ActivitySessionStatus.Completed => "completed",
            ActivitySessionStatus.Abandoned => "abandoned",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown activity status."),
        };
}
