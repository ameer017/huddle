using Domain.Chat;
using Domain.Guests;
using Domain.Matchmaking;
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
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<MatchmakingTicket> MatchmakingTickets => Set<MatchmakingTicket>();
    public DbSet<MatchmakingPreference> MatchmakingPreferences => Set<MatchmakingPreference>();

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
            room.HasOne<Activity>()
                .WithMany()
                .HasForeignKey(entity => entity.ActivityId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Activity>(activity =>
        {
            activity.ToTable("Activities");
            activity.HasKey(entity => entity.Id);
            activity.Property(entity => entity.Id).ValueGeneratedNever();
            activity.Property(entity => entity.Slug).IsRequired();
            activity.Property(entity => entity.Name).IsRequired();
            activity.HasIndex(entity => entity.Slug).IsUnique();
            activity.HasData(
                new
                {
                    ActivityCatalog.Trivia.Id,
                    ActivityCatalog.Trivia.Slug,
                    ActivityCatalog.Trivia.Name,
                    ActivityCatalog.Trivia.MinPlayers,
                    ActivityCatalog.Trivia.MaxPlayers,
                    ActivityCatalog.Trivia.Enabled,
                },
                new
                {
                    ActivityCatalog.WouldYouRather.Id,
                    ActivityCatalog.WouldYouRather.Slug,
                    ActivityCatalog.WouldYouRather.Name,
                    ActivityCatalog.WouldYouRather.MinPlayers,
                    ActivityCatalog.WouldYouRather.MaxPlayers,
                    ActivityCatalog.WouldYouRather.Enabled,
                },
                new
                {
                    ActivityCatalog.Impostor.Id,
                    ActivityCatalog.Impostor.Slug,
                    ActivityCatalog.Impostor.Name,
                    ActivityCatalog.Impostor.MinPlayers,
                    ActivityCatalog.Impostor.MaxPlayers,
                    ActivityCatalog.Impostor.Enabled,
                }
            );
        });

        modelBuilder.Entity<MatchmakingTicket>(ticket =>
        {
            ticket.ToTable("MatchmakingTickets");
            ticket.HasKey(entity => entity.Id);
            ticket.Property(entity => entity.Id).ValueGeneratedNever();
            ticket.Property(entity => entity.Language).HasMaxLength(8);
            ticket.HasIndex(entity => new { entity.GuestSessionId, entity.Status });
            ticket
                .HasIndex(entity => entity.GuestSessionId)
                .IsUnique()
                .HasFilter("Status IN (0, 1)")
                .HasDatabaseName("IX_MatchmakingTickets_GuestSessionId_Open");
            ticket.HasIndex(entity => entity.Status);
            ticket.HasIndex(entity => entity.ExpiresAt);
            ticket.HasIndex(entity => entity.ActivityId);
            ticket.HasIndex(entity => entity.RoomId);
            ticket
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.GuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
            ticket
                .HasOne<Activity>()
                .WithMany()
                .HasForeignKey(entity => entity.ActivityId)
                .OnDelete(DeleteBehavior.Restrict);
            ticket
                .HasOne<Room>()
                .WithMany()
                .HasForeignKey(entity => entity.RoomId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MatchmakingPreference>(preference =>
        {
            preference.ToTable("MatchmakingPreferences");
            preference.HasKey(entity => new { entity.TicketId, entity.InterestKey });
            preference.Property(entity => entity.InterestKey).IsRequired().HasMaxLength(
                MatchmakingLimits.MaxInterestKeyLength
            );
            preference
                .HasOne<MatchmakingTicket>()
                .WithMany()
                .HasForeignKey(entity => entity.TicketId)
                .OnDelete(DeleteBehavior.Cascade);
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
