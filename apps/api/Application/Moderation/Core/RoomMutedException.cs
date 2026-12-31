namespace Application.Moderation.Core;

public sealed class RoomMutedException : InvalidOperationException
{
    public RoomMutedException()
        : base("You are muted in this room.")
    {
    }
}
