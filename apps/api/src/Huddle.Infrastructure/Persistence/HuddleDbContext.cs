using Microsoft.EntityFrameworkCore;

namespace Huddle.Infrastructure.Persistence;

public sealed class HuddleDbContext : DbContext
{
    public HuddleDbContext(DbContextOptions<HuddleDbContext> options)
        : base(options)
    {
    }
}
