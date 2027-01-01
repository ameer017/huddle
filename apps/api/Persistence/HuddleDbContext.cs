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
    public DbSet<ModerationReport> ModerationReports => Set<ModerationReport>();
    public DbSet<ModerationReportMessage> ModerationReportMessages => Set<ModerationReportMessage>();
    public DbSet<UserBlock> UserBlocks => Set<UserBlock>();
    public DbSet<UserMute> UserMutes => Set<UserMute>();
    public DbSet<RoomBan> RoomBans => Set<RoomBan>();
    public DbSet<RoomHostMute> RoomHostMutes => Set<RoomHostMute>();
    public DbSet<ModerationAuditEvent> ModerationAuditEvents => Set<ModerationAuditEvent>();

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

        modelBuilder.Entity<ModerationReport>(report =>
        {
            report.ToTable("ModerationReports");
            report.HasKey(entity => entity.Id);
            report.Property(entity => entity.Id).ValueGeneratedNever();
            report.Property(entity => entity.Details).HasMaxLength(ModerationLimits.MaxDetailsLength);
            report.HasIndex(entity => entity.CreatedAt);
            report.HasIndex(entity => entity.RoomId);
            report
                .HasIndex(entity => new
                {
                    entity.ReporterGuestSessionId,
                    entity.TargetGuestSessionId,
                    entity.RoomId,
                })
                .IsUnique();
            report
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.ReporterGuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
            report
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.TargetGuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
            report
                .HasOne<Room>()
                .WithMany()
                .HasForeignKey(entity => entity.RoomId)
                .OnDelete(DeleteBehavior.Restrict);
            report
                .HasMany(entity => entity.Context)
                .WithOne()
                .HasForeignKey(entity => entity.ReportId)
                .OnDelete(DeleteBehavior.Cascade);
            report.Navigation(entity => entity.Context).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<ModerationReportMessage>(message =>
        {
            message.ToTable("ModerationReportMessages");
            message.HasKey(entity => entity.Id);
            message.Property(entity => entity.Id).ValueGeneratedNever();
            message.Property(entity => entity.SenderPublicId).IsRequired().HasMaxLength(64);
            message.Property(entity => entity.SenderNickname).IsRequired().HasMaxLength(20);
            message.Property(entity => entity.Body).IsRequired().HasMaxLength(MessageLimits.MaxBodyLength);
            message.HasIndex(entity => new { entity.ReportId, entity.Sequence }).IsUnique();
        });

        modelBuilder.Entity<UserBlock>(block =>
        {
            block.ToTable("UserBlocks");
            block.HasKey(entity => entity.Id);
            block.Property(entity => entity.Id).ValueGeneratedNever();
            block
                .HasIndex(entity => new { entity.BlockerGuestSessionId, entity.BlockedGuestSessionId })
                .IsUnique();
            block
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.BlockerGuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
            block
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.BlockedGuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UserMute>(mute =>
        {
            mute.ToTable("UserMutes");
            mute.HasKey(entity => entity.Id);
            mute.Property(entity => entity.Id).ValueGeneratedNever();
            mute
                .HasIndex(entity => new
                {
                    entity.RoomId,
                    entity.MuterGuestSessionId,
                    entity.MutedGuestSessionId,
                })
                .IsUnique();
            mute
                .HasOne<Room>()
                .WithMany()
                .HasForeignKey(entity => entity.RoomId)
                .OnDelete(DeleteBehavior.Cascade);
            mute
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.MuterGuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
            mute
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.MutedGuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RoomBan>(ban =>
        {
            ban.ToTable("RoomBans");
            ban.HasKey(entity => entity.Id);
            ban.Property(entity => entity.Id).ValueGeneratedNever();
            ban.HasIndex(entity => new { entity.RoomId, entity.GuestSessionId }).IsUnique();
            ban
                .HasOne<Room>()
                .WithMany()
                .HasForeignKey(entity => entity.RoomId)
                .OnDelete(DeleteBehavior.Cascade);
            ban
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.GuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RoomHostMute>(mute =>
        {
            mute.ToTable("RoomHostMutes");
            mute.HasKey(entity => entity.Id);
            mute.Property(entity => entity.Id).ValueGeneratedNever();
            mute.HasIndex(entity => new { entity.RoomId, entity.GuestSessionId }).IsUnique();
            mute
                .HasOne<Room>()
                .WithMany()
                .HasForeignKey(entity => entity.RoomId)
                .OnDelete(DeleteBehavior.Cascade);
            mute
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.GuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ModerationAuditEvent>(auditEvent =>
        {
            auditEvent.ToTable("ModerationAuditEvents");
            auditEvent.HasKey(entity => entity.Id);
            auditEvent.Property(entity => entity.Id).ValueGeneratedNever();
            auditEvent.Property(entity => entity.Action).IsRequired().HasMaxLength(32);
            auditEvent.HasIndex(entity => entity.CreatedAt);
            auditEvent.HasIndex(entity => entity.RoomId);
            auditEvent
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.ActorGuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
            auditEvent
                .HasOne<GuestSession>()
                .WithMany()
                .HasForeignKey(entity => entity.TargetGuestSessionId)
                .OnDelete(DeleteBehavior.Restrict);
            auditEvent
                .HasOne<Room>()
                .WithMany()
                .HasForeignKey(entity => entity.RoomId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
