namespace Application.Rooms.Core;

public sealed class RoomNotJoinableException : InvalidOperationException
{
    public RoomNotJoinableException()
        : base("Room is not available.")
    {
    }
}
