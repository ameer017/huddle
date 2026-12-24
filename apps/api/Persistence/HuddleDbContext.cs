using Domain.Chat;
using Domain.Guests;
using Domain.Rooms;
using Microsoft.EntityFrameworkCore;

namespace Persistence;

public class HuddleDbContext : DbContext
{
    public HuddleDbContext(DbContextOptions<HuddleDbContext> options)
        : base(options) { }

    public DbSet<GuestSession> GuestSessions => Set<GuestSession>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<RoomParticipant> RoomParticipants => Set<RoomParticipant>();
    public DbSet<RoomInvitation> RoomInvitations => Set<RoomInvitation>();
    public DbSet<Message> Messages => Set<Message>();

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

        modelBuilder.Entity<Room>(room =>
        {
            room.ToTable("Rooms");
            room.HasKey(entity => entity.Id);
            room.Property(entity => entity.Id).ValueGeneratedNever();
            room.Property(entity => entity.PublicId).IsRequired();
            room.Property(entity => entity.Title).IsRequired();
            room.Property(entity => entity.Version).IsConcurrencyToken();
            room.HasIndex(entity => entity.PublicId).IsUnique();
            room.HasIndex(entity => new { entity.Type, entity.Status, entity.CreatedAt });
            room.HasIndex(entity => entity.ActivityId);
            room.HasIndex(entity => entity.ExpiresAt);
            room.HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.HostGuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RoomParticipant>(participant =>
        {
            participant.ToTable("RoomParticipants");
            participant.HasKey(entity => entity.Id);
            participant.Property(entity => entity.Id).ValueGeneratedNever();
            participant
                .HasIndex(entity => new { entity.RoomId, entity.GuestSessionId })
                .IsUnique()
                .HasFilter("LeftAt IS NULL");
            participant.HasIndex(entity => entity.GuestSessionId);
            participant
                .HasOne<Room>()
                .WithMany()
                .HasForeignKey(entity => entity.RoomId)
                .OnDelete(DeleteBehavior.Cascade);
            participant
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.GuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RoomInvitation>(invitation =>
        {
            invitation.ToTable("RoomInvitations");
            invitation.HasKey(entity => entity.Id);
            invitation.Property(entity => entity.Id).ValueGeneratedNever();
            invitation.Property(entity => entity.TokenHash).IsRequired();
            invitation.HasIndex(entity => entity.TokenHash).IsUnique();
            invitation.HasIndex(entity => entity.RoomId);
            invitation
                .HasOne<Room>()
                .WithMany()
                .HasForeignKey(entity => entity.RoomId)
                .OnDelete(DeleteBehavior.Cascade);
            invitation
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.CreatedByGuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Message>(message =>
        {
            message.ToTable("Messages");
            message.HasKey(entity => entity.Id);
            message.Property(entity => entity.Id).ValueGeneratedNever();
            message.Property(entity => entity.Body).IsRequired().HasMaxLength(MessageLimits.MaxBodyLength);
            message.HasIndex(entity => new { entity.RoomId, entity.CreatedAt });
            message
                .HasOne<Room>()
                .WithMany()
                .HasForeignKey(entity => entity.RoomId)
                .OnDelete(DeleteBehavior.Cascade);
            message
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.SenderGuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
