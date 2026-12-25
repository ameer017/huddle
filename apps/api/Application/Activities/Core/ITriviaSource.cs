using Domain.Activities;

namespace Application.Activities.Core;

public interface ITriviaSource
{
    Task<IReadOnlyList<TriviaCategory>> ListCategoriesAsync(
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<TriviaQuestion>> DealAsync(
        int count,
        int? categoryId,
        CancellationToken cancellationToken = default
    );
}
