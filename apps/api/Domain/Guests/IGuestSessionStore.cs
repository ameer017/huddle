namespace Domain.Guests;

public interface IGuestSessionStore
{
    Task<GuestSession?> GetByTokenHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default
    );

    Task<GuestSession?> GetByPublicIdAsync(
        string publicId,
        CancellationToken cancellationToken = default
    );

    Task<GuestSession?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task AddAsync(GuestSession session, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
