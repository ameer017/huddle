using Application.Guests.Command;
using Application.Guests.Core;
using Application.Guests.Queries;
using Domain.Guests;

namespace Application.Tests.Guests;

public class GuestSessionServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreateOrRecover_creates_a_session_and_returns_the_raw_token()
    {
        var harness = CreateHarness();

        var issued = await harness.CreateSession.ExecuteAsync(null);

        Assert.NotNull(issued.RawToken);
        Assert.StartsWith("gst_", issued.Guest.PublicId);
        Assert.False(issued.Guest.HasCompletedOnboarding);
        Assert.DoesNotContain(issued.Guest.PublicId, issued.RawToken);
        Assert.Single(harness.Store.Sessions);
        Assert.Equal(harness.Tokens.HashToken(issued.RawToken), harness.Store.Sessions[0].TokenHash);
    }

    [Fact]
    public async Task CreateOrRecover_renews_an_active_session_without_a_new_token()
    {
        var harness = CreateHarness();
        var created = await harness.CreateSession.ExecuteAsync(null);
        var later = CreateHarness(harness.Store, harness.Tokens, Now.AddDays(2));

        var recovered = await later.CreateSession.ExecuteAsync(created.RawToken);

        Assert.Null(recovered.RawToken);
        Assert.Equal(created.Guest.PublicId, recovered.Guest.PublicId);
        Assert.Equal(Now.AddDays(2), harness.Store.Sessions[0].LastSeenAt);
    }

    [Fact]
    public async Task CreateOrRecover_replaces_an_expired_session()
    {
        var harness = CreateHarness();
        var created = await harness.CreateSession.ExecuteAsync(null);
        var expired = CreateHarness(harness.Store, harness.Tokens, harness.Store.Sessions[0].IdleExpiresAt);

        var replacement = await expired.CreateSession.ExecuteAsync(created.RawToken);

        Assert.NotNull(replacement.RawToken);
        Assert.NotEqual(created.Guest.PublicId, replacement.Guest.PublicId);
        Assert.Equal(GuestSessionStatus.Expired, harness.Store.Sessions[0].Status);
    }

    [Fact]
    public async Task UpdateProfile_stores_the_public_profile()
    {
        var harness = CreateHarness();
        var created = await harness.CreateSession.ExecuteAsync(null);
        await harness.AttestAge.ExecuteAsync(created.RawToken);

        var profile = await harness.UpdateProfile.ExecuteAsync(
            created.RawToken,
            new GuestProfileUpdate("  Maple  ", "  fox  ")
        );

        Assert.Equal("Maple", profile.Nickname);
        Assert.Equal("fox", profile.AvatarId);
        Assert.True(profile.HasCompletedOnboarding);
        Assert.DoesNotContain(
            profile.GetType().GetProperties(),
            property => property.Name is "Id" or "TokenHash" or "LinkedUserId"
        );
    }

    [Fact]
    public async Task UpdateProfile_rejects_an_expired_session()
    {
        var harness = CreateHarness();
        var created = await harness.CreateSession.ExecuteAsync(null);
        var expired = CreateHarness(harness.Store, harness.Tokens, harness.Store.Sessions[0].IdleExpiresAt);

        await Assert.ThrowsAsync<GuestSessionInactiveException>(() =>
            expired.UpdateProfile.ExecuteAsync(
                created.RawToken,
                new GuestProfileUpdate("Maple", "fox")
            )
        );
        Assert.Equal(GuestSessionStatus.Expired, harness.Store.Sessions[0].Status);
    }

    [Fact]
    public async Task UpdateProfile_rejects_a_session_without_age_attestation()
    {
        var harness = CreateHarness();
        var created = await harness.CreateSession.ExecuteAsync(null);

        await Assert.ThrowsAsync<GuestAgeNotAttestedException>(() =>
            harness.UpdateProfile.ExecuteAsync(
                created.RawToken,
                new GuestProfileUpdate("Maple", "fox")
            )
        );
        Assert.Null(harness.Store.Sessions[0].Nickname);
        Assert.False(harness.Store.Sessions[0].AgeAttested);
    }

    [Fact]
    public async Task UpdateProfile_rejects_an_unknown_avatar()
    {
        var harness = CreateHarness();
        var created = await harness.CreateSession.ExecuteAsync(null);
        await harness.AttestAge.ExecuteAsync(created.RawToken);

        var error = await Assert.ThrowsAsync<ArgumentException>(() =>
            harness.UpdateProfile.ExecuteAsync(
                created.RawToken,
                new GuestProfileUpdate("Maple", "avatar-01")
            )
        );
        Assert.Equal("avatarId", error.ParamName);
        Assert.Null(harness.Store.Sessions[0].Nickname);
    }

    [Fact]
    public async Task AttestAge_sets_the_flag()
    {
        var harness = CreateHarness();
        var created = await harness.CreateSession.ExecuteAsync(null);

        var profile = await harness.AttestAge.ExecuteAsync(created.RawToken);

        Assert.True(profile.AgeAttested);
    }

    [Fact]
    public async Task Logout_revokes_the_session()
    {
        var harness = CreateHarness();
        var created = await harness.CreateSession.ExecuteAsync(null);

        await harness.Logout.ExecuteAsync(created.RawToken);

        Assert.Equal(GuestSessionStatus.Revoked, harness.Store.Sessions[0].Status);
        Assert.Equal(Now, harness.Store.Sessions[0].RevokedAt);
    }

    [Fact]
    public async Task GetCurrent_rejects_a_missing_token()
    {
        var harness = CreateHarness();

        await Assert.ThrowsAsync<GuestSessionInactiveException>(() =>
            harness.GetCurrent.ExecuteAsync(null)
        );
    }

    private static GuestHarness CreateHarness(
        InMemoryGuestSessionStore? store = null,
        GuestTokenService? tokens = null,
        DateTimeOffset? now = null
    )
    {
        store ??= new InMemoryGuestSessionStore();
        tokens ??= new GuestTokenService();
        var clock = new FixedTimeProvider(now ?? Now);
        var lookup = new GuestSessionLookup(store, tokens, clock);
        return new GuestHarness(
            store,
            tokens,
            new CreateSession(store, tokens, lookup, clock),
            new UpdateProfile(store, lookup, clock),
            new AttestAge(store, lookup, clock),
            new Logout(store, lookup, clock),
            new GetCurrent(lookup)
        );
    }

    private sealed record GuestHarness(
        InMemoryGuestSessionStore Store,
        GuestTokenService Tokens,
        CreateSession CreateSession,
        UpdateProfile UpdateProfile,
        AttestAge AttestAge,
        Logout Logout,
        GetCurrent GetCurrent
    );

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now)
        {
            _now = now;
        }

        public override DateTimeOffset GetUtcNow() => _now;
    }

    private sealed class InMemoryGuestSessionStore : IGuestSessionStore
    {
        public List<GuestSession> Sessions { get; } = [];

        public Task<GuestSession?> GetByTokenHashAsync(
            string tokenHash,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult(Sessions.FirstOrDefault(session => session.TokenHash == tokenHash));

        public Task<GuestSession?> GetByPublicIdAsync(
            string publicId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult(Sessions.FirstOrDefault(session => session.PublicId == publicId));

        public Task<GuestSession?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(Sessions.FirstOrDefault(session => session.Id == id));

        public Task AddAsync(
            GuestSession session,
            CancellationToken cancellationToken = default
        )
        {
            Sessions.Add(session);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
