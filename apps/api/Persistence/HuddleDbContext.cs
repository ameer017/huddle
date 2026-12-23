using Domain.Guests;
using Microsoft.EntityFrameworkCore;

namespace Persistence;

public class HuddleDbContext : DbContext
{
    public HuddleDbContext(DbContextOptions<HuddleDbContext> options)
        : base(options) { }

    public DbSet<GuestSession> GuestSessions => Set<GuestSession>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GuestSession>(guest =>
        {
            guest.HasKey(session => session.Id);
            guest.Property(session => session.Id).ValueGeneratedNever();
            guest.Property(session => session.PublicId).IsRequired();
            guest.Property(session => session.TokenHash).IsRequired();
            guest.HasIndex(session => session.PublicId).IsUnique();
            guest.HasIndex(session => session.TokenHash).IsUnique();
            guest.HasIndex(session => session.IdleExpiresAt);
            guest.HasIndex(session => session.LinkedUserId);
        });
    }
}
