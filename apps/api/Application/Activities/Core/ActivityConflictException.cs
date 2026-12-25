namespace Application.Activities.Core;

public sealed class ActivityConflictException : Exception
{
    public ActivityConflictException(string message)
        : base(message) { }
}
