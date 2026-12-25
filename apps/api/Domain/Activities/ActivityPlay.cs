namespace Domain.Activities;

public sealed class ActivityPlay
{
    public ActivityPlay(
        ActivitySession session,
        IList<ActivityParticipant> participants,
        IList<ActivityRound> rounds,
        IList<ActivityResponse> responses
    )
    {
        Session = session;
        Participants = participants;
        Rounds = rounds;
        Responses = responses;
    }

    public ActivitySession Session { get; }
    public IList<ActivityParticipant> Participants { get; }
    public IList<ActivityRound> Rounds { get; }
    public IList<ActivityResponse> Responses { get; }

    public IReadOnlyList<ActivityParticipant> ActivePlayers =>
        Participants.Where(player => player.IsActive).ToList();

    public ActivityRound CurrentRound =>
        Rounds.FirstOrDefault(round => round.RoundNumber == Session.CurrentRound)
        ?? throw new InvalidOperationException("Current round is missing.");

    public IReadOnlyList<ActivityResponse> CurrentResponses(string responseType) =>
        Responses
            .Where(response =>
                response.RoundId == CurrentRound.Id && response.ResponseType == responseType
            )
            .ToList();

    public bool HasSubmitted(Guid guestSessionId, string responseType) =>
        CurrentResponses(responseType).Any(response => response.GuestSessionId == guestSessionId);
}
