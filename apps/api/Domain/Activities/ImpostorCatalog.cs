namespace Domain.Activities;

public static class ImpostorCatalog
{
    public const string CivilianRole = "civilian";
    public const string ImpostorRole = "impostor";

    public static readonly IReadOnlyList<ImpostorWord> Words =
    [
        new("Food", "Pizza"),
        new("Places", "Beach"),
        new("Animals", "Penguin"),
        new("Music", "Guitar"),
        new("Sports", "Tennis"),
        new("Home", "Kitchen"),
        new("Travel", "Airport"),
        new("Weather", "Thunder"),
    ];

    public static ImpostorWord Deal(Random random) => Words[random.Next(Words.Count)];
}
