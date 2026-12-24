namespace Application.Rooms.Core;

public sealed class RoomFullException : InvalidOperationException
{
    public RoomFullException()
        : base("Room is full.")
    {
    }
}
