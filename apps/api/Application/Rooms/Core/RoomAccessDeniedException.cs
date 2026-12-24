namespace Application.Rooms.Core;

public sealed class RoomAccessDeniedException : InvalidOperationException
{
    public RoomAccessDeniedException()
        : base("Room access is denied.")
    {
    }
}
