using System.Net;
using System.Net.Http.Json;
using API.Guests;
using API.Tests.Guests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Persistence;

namespace API.Tests.Security;

public class MvpScopeTests
{
    [Theory]
    [InlineData("/api/communities")]
    [InlineData("/api/users")]
    [InlineData("/api/accounts")]
    [InlineData("/api/auth/register")]
    [InlineData("/api/follows")]
    public async Task Later_identity_and_community_routes_are_absent(string path)
    {
        await using var factory = new GuestSessionApiFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateSession_leaves_the_account_link_unused()
    {
        await using var factory = new GuestSessionApiFactory();
        var client = factory.CreateClient();
        await AttachCsrfAsync(client);

        var created = await client.PostAsync("/api/guest/create-session", null);
        var body = await created.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.DoesNotContain("linkedUserId", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("email", body, StringComparison.OrdinalIgnoreCase);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HuddleDbContext>();
        var sessions = await db.GuestSessions.ToListAsync();
        Assert.NotEmpty(sessions);
        Assert.All(sessions, session => Assert.Null(session.LinkedUserId));
    }

    private static async Task AttachCsrfAsync(HttpClient client)
    {
        var csrf = await client.GetAsync("/api/guest/csrf");
        var payload = await csrf.Content.ReadFromJsonAsync<CsrfToken>();
        Assert.NotNull(payload);
        client.DefaultRequestHeaders.Remove(GuestCsrf.HeaderName);
        client.DefaultRequestHeaders.Add(GuestCsrf.HeaderName, payload.Token);
    }

    private sealed record CsrfToken(string Token);
}
