namespace Application.Moderation.Core;

public sealed class RoomBannedException : InvalidOperationException
{
    public RoomBannedException()
        : base("You cannot join this room.")
    {
    }
}
