namespace Domain.Activities;

public static class ImpostorCatalog
{
    public const string CivilianRole = "civilian";
    public const string ImpostorRole = "impostor";

    public static readonly IReadOnlyList<ImpostorWord> Words =
    [
        new("Food", "Pizza"),
        new("Food", "Sushi"),
        new("Food", "Bread"),
        new("Places", "Beach"),
        new("Places", "Museum"),
        new("Places", "Library"),
        new("Animals", "Penguin"),
        new("Animals", "Dolphin"),
        new("Animals", "Rabbit"),
        new("Music", "Guitar"),
        new("Music", "Piano"),
        new("Music", "Drums"),
        new("Sports", "Tennis"),
        new("Sports", "Soccer"),
        new("Sports", "Boxing"),
        new("Home", "Kitchen"),
        new("Home", "Garden"),
        new("Home", "Attic"),
        new("Travel", "Airport"),
        new("Travel", "Harbour"),
        new("Travel", "Station"),
        new("Weather", "Thunder"),
        new("Weather", "Blizzard"),
        new("Weather", "Rainbow"),
    ];

    public static ImpostorWord Deal(Random random) => Words[random.Next(Words.Count)];

    public static IReadOnlyList<string> WordsInCategory(string category) =>
        Words
            .Where(word => string.Equals(word.Category, category, StringComparison.OrdinalIgnoreCase))
            .Select(word => word.Word)
            .ToList();
}
