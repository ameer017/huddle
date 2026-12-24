namespace Application.Rooms.Core;

public sealed class RoomNotFoundException : InvalidOperationException
{
    public RoomNotFoundException()
        : base("Room was not found.")
    {
    }
}
