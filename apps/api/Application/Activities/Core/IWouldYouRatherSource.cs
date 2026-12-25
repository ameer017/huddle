using Domain.Activities;

namespace Application.Activities.Core;

public interface IWouldYouRatherSource
{
    Task<IReadOnlyList<WouldYouRatherPrompt>> DealAsync(
        int count,
        CancellationToken cancellationToken = default
    );
}
