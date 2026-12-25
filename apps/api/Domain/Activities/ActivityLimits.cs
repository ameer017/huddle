namespace Domain.Activities;

public static class ActivityLimits
{
    public const int RoundCount = 5;
    public const int ImpostorRoundCount = 3;
    public const int MaxClueLength = 40;
    public const int TriviaOptionCount = 4;
    public const int MaxTriviaPromptLength = 300;
    public const int MaxTriviaOptionLength = 120;
    public const int MaxWouldYouRatherPromptLength = 300;
    public const int MaxWouldYouRatherOptionLength = 160;
    public const int MaxTriviaFetchCount = 50;
    public const int TriviaCorrectScore = 100;
    public const int TriviaTimeBonus = 50;
    public const int ImpostorCivilianScore = 100;
    public const int ImpostorSurvivorScore = 150;

    public static readonly TimeSpan WouldYouRatherVote = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan WouldYouRatherReveal = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan WouldYouRatherDiscussion = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan TriviaAnswer = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan TriviaReveal = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan TriviaDiscussion = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan ImpostorRoles = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan ImpostorClue = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan ImpostorDiscussion = TimeSpan.FromSeconds(45);
    public static readonly TimeSpan ImpostorVote = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan ImpostorReveal = TimeSpan.FromSeconds(10);
}
