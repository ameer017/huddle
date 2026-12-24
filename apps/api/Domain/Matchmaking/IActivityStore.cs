namespace Domain.Matchmaking;

public interface IActivityStore
{
    Task<Activity?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default);

    Task<Activity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
