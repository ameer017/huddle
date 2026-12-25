namespace Domain.Activities;

public static class TriviaCatalog
{
    public static readonly IReadOnlyList<TriviaQuestion> Questions =
    [
        new("Which planet is known as the Red Planet?", ["Venus", "Mars", "Jupiter", "Mercury"], 1),
        new("How many sides does a hexagon have?", ["5", "6", "7", "8"], 1),
        new("What is the largest ocean on Earth?", ["Atlantic", "Indian", "Arctic", "Pacific"], 3),
        new("Which instrument has 88 keys?", ["Guitar", "Violin", "Piano", "Flute"], 2),
        new("What gas do plants absorb from the air?", ["Oxygen", "Nitrogen", "Carbon dioxide", "Helium"], 2),
        new("Which country is home to the kangaroo?", ["India", "Australia", "Brazil", "Canada"], 1),
        new("How many minutes are in two hours?", ["60", "90", "120", "180"], 2),
        new("What is the capital of Japan?", ["Seoul", "Beijing", "Tokyo", "Bangkok"], 2),
    ];

    public static IReadOnlyList<TriviaQuestion> Deal(int count, Random random)
    {
        if (count < 1 || count > Questions.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        return Questions.OrderBy(_ => random.Next()).Take(count).ToList();
    }
}
