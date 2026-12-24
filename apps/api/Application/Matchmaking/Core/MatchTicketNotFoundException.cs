namespace Application.Matchmaking.Core;

public sealed class MatchTicketNotFoundException : Exception
{
    public MatchTicketNotFoundException()
        : base("No active matchmaking ticket.") { }
}
