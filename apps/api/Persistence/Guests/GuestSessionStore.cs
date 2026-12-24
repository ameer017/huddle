using Domain.Guests;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Guests;

public class GuestSessionStore : IGuestSessionStore
{
    private readonly HuddleDbContext _context;

    public GuestSessionStore(HuddleDbContext context)
    {
        _context = context;
    }

    public Task<GuestSession?> GetByTokenHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default
    ) =>
        _context.GuestSessions.FirstOrDefaultAsync(
            session => session.TokenHash == tokenHash,
            cancellationToken
        );

    public Task<GuestSession?> GetByPublicIdAsync(
        string publicId,
        CancellationToken cancellationToken = default
    ) =>
        _context.GuestSessions.FirstOrDefaultAsync(
            session => session.PublicId == publicId,
            cancellationToken
        );

    public Task<GuestSession?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default
    ) => _context.GuestSessions.FirstOrDefaultAsync(session => session.Id == id, cancellationToken);

    public async Task AddAsync(
        GuestSession session,
        CancellationToken cancellationToken = default
    )
    {
        await _context.GuestSessions.AddAsync(session, cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _context.SaveChangesAsync(cancellationToken);
}
