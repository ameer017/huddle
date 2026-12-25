using Domain.Activities;

namespace Application.Activities.Core;

public sealed class TriviaCategoryCache
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _fetch = new(1, 1);
    private IReadOnlyList<TriviaCategory> _categories = [];
    private DateTimeOffset _expiresAt;

    public Task WaitAsync(CancellationToken cancellationToken) => _fetch.WaitAsync(cancellationToken);

    public void Release() => _fetch.Release();

    public bool TryGet(DateTimeOffset now, out IReadOnlyList<TriviaCategory> categories)
    {
        lock (_gate)
        {
            if (_categories.Count > 0 && now < _expiresAt)
            {
                categories = _categories;
                return true;
            }
        }

        categories = [];
        return false;
    }

    public void Set(IReadOnlyList<TriviaCategory> categories, DateTimeOffset expiresAt)
    {
        lock (_gate)
        {
            _categories = categories;
            _expiresAt = expiresAt;
        }
    }
}
