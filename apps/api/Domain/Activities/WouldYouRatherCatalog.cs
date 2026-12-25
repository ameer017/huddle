namespace Domain.Activities;

public static class WouldYouRatherCatalog
{
    public static readonly IReadOnlyList<WouldYouRatherPrompt> Prompts =
    [
        new("Stay in or go out?", "Stay in", "Go out"),
        new("Talk for hours or play a game?", "Talk for hours", "Play a game"),
        new("Plan the night or improvise?", "Plan it", "Improvise"),
        new("Music loud or conversation first?", "Music loud", "Conversation first"),
        new("Meet new people or stick with friends?", "Meet new people", "Stick with friends"),
        new("Cook together or order in?", "Cook together", "Order in"),
        new("Early start or late night?", "Early start", "Late night"),
        new("One long hangout or several short ones?", "One long hangout", "Several short ones"),
    ];

    public static IReadOnlyList<WouldYouRatherPrompt> Deal(int count, Random random)
    {
        if (count < 1 || count > Prompts.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        return Prompts.OrderBy(_ => random.Next()).Take(count).ToList();
    }
}
