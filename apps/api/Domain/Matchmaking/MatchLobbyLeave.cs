namespace Domain.Matchmaking;

public sealed record MatchLobbyLeave(Guid GuestSessionId, bool LastConnection);
