namespace Application.Moderation.Core;

public sealed class ParticipantNotFoundException : InvalidOperationException
{
    public ParticipantNotFoundException()
        : base("Participant was not found.")
    {
    }
}
