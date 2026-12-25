namespace Domain.Activities;

public sealed class ActivityTiming
{
    public int RoundCount { get; init; } = ActivityLimits.RoundCount;
    public int ImpostorRoundCount { get; init; } = ActivityLimits.ImpostorRoundCount;
    public TimeSpan WouldYouRatherVote { get; init; } = ActivityLimits.WouldYouRatherVote;
    public TimeSpan WouldYouRatherReveal { get; init; } = ActivityLimits.WouldYouRatherReveal;
    public TimeSpan WouldYouRatherDiscussion { get; init; } = ActivityLimits.WouldYouRatherDiscussion;
    public TimeSpan TriviaAnswer { get; init; } = ActivityLimits.TriviaAnswer;
    public TimeSpan TriviaReveal { get; init; } = ActivityLimits.TriviaReveal;
    public TimeSpan TriviaDiscussion { get; init; } = ActivityLimits.TriviaDiscussion;
    public TimeSpan ImpostorRoles { get; init; } = ActivityLimits.ImpostorRoles;
    public TimeSpan ImpostorClue { get; init; } = ActivityLimits.ImpostorClue;
    public TimeSpan ImpostorDiscussion { get; init; } = ActivityLimits.ImpostorDiscussion;
    public TimeSpan ImpostorVote { get; init; } = ActivityLimits.ImpostorVote;
    public TimeSpan ImpostorReveal { get; init; } = ActivityLimits.ImpostorReveal;
}
