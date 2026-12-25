namespace Domain.Activities;

public interface IActivityModule
{
    string Slug { get; }

    int RoundCount(ActivityTiming timing);

    void Start(
        ActivityPlay play,
        DateTimeOffset now,
        ActivityTiming timing,
        Random random
    );

    ActivityResponse Accept(
        ActivityPlay play,
        ActivityParticipant player,
        ActivityAction action,
        DateTimeOffset now,
        IReadOnlyDictionary<string, Guid> publicIds
    );

    bool AllSubmitted(ActivityPlay play);

    void Advance(ActivityPlay play, DateTimeOffset now, ActivityTiming timing, Random random);

    object PublicView(ActivityPlay play, IReadOnlyDictionary<Guid, string> publicIds);

    object PrivateView(
        ActivityPlay play,
        ActivityParticipant viewer,
        IReadOnlyDictionary<Guid, string> publicIds
    );
}
