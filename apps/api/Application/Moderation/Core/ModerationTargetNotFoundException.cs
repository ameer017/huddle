namespace Application.Moderation.Core;

public sealed class ModerationTargetNotFoundException : InvalidOperationException
{
    public ModerationTargetNotFoundException()
        : base("Participant was not found.")
    {
    }
}
