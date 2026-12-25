namespace Application.Activities.Core;

public sealed record ActivityPlayerView(
    string PublicId,
    string Nickname,
    string AvatarId,
    int Score,
    bool Submitted
);
