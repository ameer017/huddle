namespace Application.Activities.Core;

public sealed class ActivityNotFoundException : Exception
{
    public ActivityNotFoundException()
        : base("Activity was not found.") { }
}
