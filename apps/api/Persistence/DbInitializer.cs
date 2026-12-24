using Domain.Guests;
using Microsoft.EntityFrameworkCore;

namespace Persistence;

public class DbInitializer
{
    public static async Task SeedData(HuddleDbContext context)
    {
        if (await context.GuestSessions.AnyAsync())
        {
            return;
        }

        var sessions = new List<GuestSession>
        {
            CreateOnboardedSession(
                "2026-12-20T18:00:00Z",
                "2026-12-22T16:40:00Z",
                "11111111-1111-4111-8111-111111111101",
                "gst_maple",
                "mock-hash-guest-maple",
                "Maple",
                "fox"
            ),
            CreateOnboardedSession(
                "2026-12-20T18:10:00Z",
                "2026-12-22T16:42:00Z",
                "11111111-1111-4111-8111-111111111102",
                "gst_rio",
                "mock-hash-guest-rio",
                "Rio",
                "bear"
            ),
            CreateOnboardedSession(
                "2026-12-21T09:00:00Z",
                "2026-12-22T16:35:00Z",
                "11111111-1111-4111-8111-111111111103",
                "gst_nell",
                "mock-hash-guest-nell",
                "Nell",
                "cat"
            ),
            CreateOnboardedSession(
                "2026-12-21T11:20:00Z",
                "2026-12-22T16:38:00Z",
                "11111111-1111-4111-8111-111111111104",
                "gst_kojo",
                "mock-hash-guest-kojo",
                "Kojo",
                "owl"
            ),
            CreateOnboardedSession(
                "2026-12-21T14:00:00Z",
                "2026-12-22T16:10:00Z",
                "11111111-1111-4111-8111-111111111105",
                "gst_pax",
                "mock-hash-guest-pax",
                "Pax",
                "bunny"
            ),
            CreateOnboardedSession(
                "2026-12-21T19:30:00Z",
                "2026-12-22T15:55:00Z",
                "11111111-1111-4111-8111-111111111106",
                "gst_mina",
                "mock-hash-guest-mina",
                "Mina",
                "sprout"
            ),
            CreateOnboardedSession(
                "2026-12-22T10:00:00Z",
                "2026-12-22T16:20:00Z",
                "11111111-1111-4111-8111-111111111107",
                "gst_otto",
                "mock-hash-guest-otto",
                "Otto",
                "moon"
            ),
            CreateExpiredSession()
        };

        context.GuestSessions.AddRange(sessions);
        await context.SaveChangesAsync();
    }

    private static GuestSession CreateOnboardedSession(
        string createdAt,
        string lastSeenAt,
        string id,
        string publicId,
        string tokenHash,
        string nickname,
        string avatarId
    )
    {
        var created = DateTimeOffset.Parse(createdAt);
        var lastSeen = DateTimeOffset.Parse(lastSeenAt);
        var session = new GuestSession(created, Guid.Parse(id), publicId, tokenHash);
        session.AttestAge(created);
        session.Onboard(created, nickname, avatarId);
        session.Renew(lastSeen);
        return session;
    }

    private static GuestSession CreateExpiredSession()
    {
        var created = DateTimeOffset.Parse("2026-12-01T08:00:00Z");
        var session = new GuestSession(
            created,
            Guid.Parse("11111111-1111-4111-8111-111111111108"),
            "gst_lumen",
            "mock-hash-guest-lumen"
        );
        session.AttestAge(created);
        session.Onboard(created, "Lumen", "ghost");
        session.Expire(session.IdleExpiresAt);
        return session;
    }
}
