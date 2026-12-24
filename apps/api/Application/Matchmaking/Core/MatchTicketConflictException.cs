namespace Application.Matchmaking.Core;

public sealed class MatchTicketConflictException : Exception
{
    public MatchTicketConflictException(string message)
        : base(message) { }
}
