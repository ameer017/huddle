using Domain.Activities;
using Domain.Chat;
using Domain.Guests;
using Domain.Matchmaking;
using Domain.Moderation;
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
    public DbSet<ActivitySession> ActivitySessions => Set<ActivitySession>();
    public DbSet<ActivityParticipant> ActivityParticipants => Set<ActivityParticipant>();
    public DbSet<ActivityRound> ActivityRounds => Set<ActivityRound>();
    public DbSet<ActivityResponse> ActivityResponses => Set<ActivityResponse>();
    public DbSet<UserBlock> UserBlocks => Set<UserBlock>();
    public DbSet<UserMute> UserMutes => Set<UserMute>();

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

        modelBuilder.Entity<UserBlock>(block =>
        {
            block.ToTable("UserBlocks");
            block.HasKey(entity => new
            {
                entity.BlockerGuestSessionId,
                entity.BlockedGuestSessionId,
            });
            block
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.BlockerGuestSessionId)
                .OnDelete(DeleteBehavior.Cascade);
            block
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.BlockedGuestSessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserMute>(mute =>
        {
            mute.ToTable("UserMutes");
            mute.HasKey(entity => entity.Id);
            mute.Property(entity => entity.Id).ValueGeneratedNever();
            mute.HasIndex(entity => new
                {
                    entity.RoomId,
                    entity.MutedByGuestSessionId,
                    entity.MutedGuestSessionId,
                })
                .IsUnique();
            mute.HasOne<Room>()
                .WithMany()
                .HasForeignKey(entity => entity.RoomId)
                .OnDelete(DeleteBehavior.Cascade);
            mute.HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.MutedByGuestSessionId)
                .OnDelete(DeleteBehavior.Cascade);
            mute.HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.MutedGuestSessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ActivitySession>(session =>
        {
            session.ToTable("ActivitySessions");
            session.HasKey(entity => entity.Id);
            session.Property(entity => entity.Id).ValueGeneratedNever();
            session.Property(entity => entity.SecretState).IsRequired();
            session.Property(entity => entity.PublicState).IsRequired();
            session.Property(entity => entity.Version).IsConcurrencyToken();
            session.HasIndex(entity => entity.RoomId);
            session.HasIndex(entity => entity.Status);
            session
                .HasIndex(entity => entity.RoomId)
                .IsUnique()
                .HasFilter("Status IN (0, 1, 2)")
                .HasDatabaseName("IX_ActivitySessions_RoomId_Open");
            session
                .HasOne<Room>()
                .WithMany()
                .HasForeignKey(entity => entity.RoomId)
                .OnDelete(DeleteBehavior.Cascade);
            session
                .HasOne<Activity>()
                .WithMany()
                .HasForeignKey(entity => entity.ActivityId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ActivityParticipant>(participant =>
        {
            participant.ToTable("ActivityParticipants");
            participant.HasKey(entity => entity.Id);
            participant.Property(entity => entity.Id).ValueGeneratedNever();
            participant.Property(entity => entity.Role).HasMaxLength(16);
            participant
                .HasIndex(entity => new { entity.SessionId, entity.GuestSessionId })
                .IsUnique();
            participant
                .HasOne<ActivitySession>()
                .WithMany()
                .HasForeignKey(entity => entity.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
            participant
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.GuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ActivityRound>(round =>
        {
            round.ToTable("ActivityRounds");
            round.HasKey(entity => entity.Id);
            round.Property(entity => entity.Id).ValueGeneratedNever();
            round.Property(entity => entity.Phase).IsRequired().HasMaxLength(32);
            round.Property(entity => entity.SecretState).IsRequired();
            round.Property(entity => entity.PublicState).IsRequired();
            round.HasIndex(entity => new { entity.SessionId, entity.RoundNumber }).IsUnique();
            round
                .HasOne<ActivitySession>()
                .WithMany()
                .HasForeignKey(entity => entity.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ActivityResponse>(response =>
        {
            response.ToTable("ActivityResponses");
            response.HasKey(entity => entity.Id);
            response.Property(entity => entity.Id).ValueGeneratedNever();
            response.Property(entity => entity.ResponseType).IsRequired().HasMaxLength(32);
            response.Property(entity => entity.Payload).IsRequired();
            response
                .HasIndex(entity => new
                {
                    entity.RoundId,
                    entity.GuestSessionId,
                    entity.ResponseType,
                })
                .IsUnique();
            response
                .HasOne<ActivitySession>()
                .WithMany()
                .HasForeignKey(entity => entity.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
            response
                .HasOne<ActivityRound>()
                .WithMany()
                .HasForeignKey(entity => entity.RoundId)
                .OnDelete(DeleteBehavior.Cascade);
            response
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.GuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
