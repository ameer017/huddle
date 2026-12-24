namespace Domain.Rooms;

public static class RoomLimits
{
    public const int MinTitleLength = 1;
    public const int MaxTitleLength = 60;
    public const int MinCapacity = 2;
    public const int MaxCapacity = 16;
    public const int DefaultPublicCapacity = 12;
    public const int DefaultPrivateCapacity = 8;
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    public static int DefaultCapacity(RoomType type) =>
        type == RoomType.Private ? DefaultPrivateCapacity : DefaultPublicCapacity;
}
