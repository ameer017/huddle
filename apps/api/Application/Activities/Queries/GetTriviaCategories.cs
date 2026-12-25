using Application.Activities.Core;
using Application.Guests.Core;

namespace Application.Activities.Queries;

public sealed class GetTriviaCategories
{
    private readonly GuestSessionLookup _guests;
    private readonly ITriviaSource _trivia;

    public GetTriviaCategories(GuestSessionLookup guests, ITriviaSource trivia)
    {
        _guests = guests;
        _trivia = trivia;
    }

    public async Task<IReadOnlyList<TriviaCategoryView>> ExecuteAsync(
        string? rawToken,
        CancellationToken cancellationToken = default
    )
    {
        await _guests.RequireOnboardedAsync(rawToken, cancellationToken);
        var categories = await _trivia.ListCategoriesAsync(cancellationToken);
        return categories.Select(category => new TriviaCategoryView(category.Id, category.Name)).ToList();
    }
}
