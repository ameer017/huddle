using Domain.Matchmaking;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Matchmaking;

public class ActivityStore : IActivityStore
{
    private readonly HuddleDbContext _context;

    public ActivityStore(HuddleDbContext context)
    {
        _context = context;
    }

    public Task<Activity?> GetBySlugAsync(
        string slug,
        CancellationToken cancellationToken = default
    )
    {
        var normalized = Activity.NormalizeSlug(slug);
        return _context.Activities.FirstOrDefaultAsync(
            activity => activity.Slug == normalized,
            cancellationToken
        );
    }

    public Task<Activity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _context.Activities.FirstOrDefaultAsync(activity => activity.Id == id, cancellationToken);
}
