namespace Application.Matchmaking.Core;

public interface IMatchNotifier
{
    Task NotifyMatchFoundAsync(
        IReadOnlyList<Guid> guestSessionIds,
        MatchTicketView ticket,
        CancellationToken cancellationToken = default
    );

    Task NotifyTicketChangedAsync(
        Guid guestSessionId,
        MatchTicketView? ticket,
        CancellationToken cancellationToken = default
    );
}
