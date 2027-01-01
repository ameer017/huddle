using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using API.Guests;
using Application.Guests.Core;

namespace API.Tests.Guests;

public class GuestSessionControllerTests : IClassFixture<GuestSessionApiFactory>
{
    private readonly GuestSessionApiFactory _factory;

    public GuestSessionControllerTests(GuestSessionApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetCurrent_rejects_a_missing_cookie()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/guest/session");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task GetCurrent_rejects_an_unknown_token()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("Cookie", $"{GuestSessionCookie.Name}=unknown-token");

        var response = await client.GetAsync("/api/guest/session");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateSession_sets_the_cookie_and_returns_the_public_profile()
    {
        var client = await CreateReadyClientAsync();

        var response = await client.PostAsync("/api/guest/create-session", null);
        var body = await response.Content.ReadAsStringAsync();
        var profile = ReadProfile(body);
        var setCookie = ReadSetCookie(response, GuestSessionCookie.Name);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(profile);
        Assert.StartsWith("gst_", profile.PublicId);
        Assert.False(profile.HasCompletedOnboarding);
        AssertPublicBody(body);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=none", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("partitioned", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(ReadCookieValue(setCookie, GuestSessionCookie.Name), body);
    }

    [Fact]
    public async Task CreateSession_rejects_a_missing_csrf_token()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/guest/create-session", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task CreateSession_recovers_the_active_cookie_session()
    {
        var client = await CreateReadyClientAsync();
        var created = ReadProfile(
            await (
                await client.PostAsync("/api/guest/create-session", null)
            ).Content.ReadAsStringAsync()
        );

        var recoveredResponse = await client.PostAsync("/api/guest/create-session", null);
        var recovered = ReadProfile(await recoveredResponse.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, recoveredResponse.StatusCode);
        Assert.NotNull(created);
        Assert.NotNull(recovered);
        Assert.Equal(created.PublicId, recovered.PublicId);
        Assert.DoesNotContain(
            recoveredResponse.Headers.TryGetValues("Set-Cookie", out var values) ? values : [],
            value => value.StartsWith($"{GuestSessionCookie.Name}=", StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task GetCurrent_returns_the_public_profile_for_the_cookie_session()
    {
        var client = await CreateReadyClientAsync();
        var createdResponse = await client.PostAsync("/api/guest/create-session", null);
        var created = ReadProfile(await createdResponse.Content.ReadAsStringAsync());

        var response = await client.GetAsync("/api/guest/session");
        var body = await response.Content.ReadAsStringAsync();
        var profile = ReadProfile(body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(created);
        Assert.NotNull(profile);
        Assert.Equal(created.PublicId, profile.PublicId);
        Assert.False(profile.HasCompletedOnboarding);
        AssertPublicBody(body);
    }

    [Fact]
    public async Task GetCurrent_rejects_an_expired_session()
    {
        await using var factory = new GuestSessionApiFactory();
        var client = await CreateReadyClientAsync(factory);
        await client.PostAsync("/api/guest/create-session", null);
        factory.Clock.Advance(TimeSpan.FromDays(7));

        var response = await client.GetAsync("/api/guest/session");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UpdateProfile_rejects_an_expired_session()
    {
        await using var factory = new GuestSessionApiFactory();
        var client = await CreateReadyClientAsync(factory);
        await client.PostAsync("/api/guest/create-session", null);
        factory.Clock.Advance(TimeSpan.FromDays(7));

        var response = await client.PatchAsync(
            "/api/guest/update-profile",
            JsonBody(new GuestProfileUpdate("Maple", "fox"))
        );

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AttestAge_rejects_an_expired_session()
    {
        await using var factory = new GuestSessionApiFactory();
        var client = await CreateReadyClientAsync(factory);
        await client.PostAsync("/api/guest/create-session", null);
        factory.Clock.Advance(TimeSpan.FromDays(7));

        var response = await client.PostAsync("/api/guest/attest-age", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UpdateProfile_rejects_an_invalid_nickname()
    {
        var client = await CreateReadyClientAsync();
        await client.PostAsync("/api/guest/create-session", null);
        await client.PostAsync("/api/guest/attest-age", null);

        var response = await client.PatchAsync(
            "/api/guest/update-profile",
            JsonBody(new GuestProfileUpdate("ab", "fox"))
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task UpdateProfile_rejects_a_blank_avatar()
    {
        var client = await CreateReadyClientAsync();
        await client.PostAsync("/api/guest/create-session", null);
        await client.PostAsync("/api/guest/attest-age", null);

        var response = await client.PatchAsync(
            "/api/guest/update-profile",
            JsonBody(new GuestProfileUpdate("Maple", "  "))
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task UpdateProfile_rejects_an_unknown_avatar()
    {
        var client = await CreateReadyClientAsync();
        await client.PostAsync("/api/guest/create-session", null);
        await client.PostAsync("/api/guest/attest-age", null);

        var response = await client.PatchAsync(
            "/api/guest/update-profile",
            JsonBody(new GuestProfileUpdate("Maple", "avatar-01"))
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadAsStringAsync();
        Assert.Contains("Avatar is not allowed.", problem);
        Assert.DoesNotContain("Parameter", problem, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UpdateProfile_rejects_a_session_without_age_attestation()
    {
        var client = await CreateReadyClientAsync();
        await client.PostAsync("/api/guest/create-session", null);

        var response = await client.PatchAsync(
            "/api/guest/update-profile",
            JsonBody(new GuestProfileUpdate("Maple", "fox"))
        );
        var current = ReadProfile(
            await (await client.GetAsync("/api/guest/session")).Content.ReadAsStringAsync()
        );

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(current);
        Assert.False(current.HasCompletedOnboarding);
        Assert.False(current.AgeAttested);
    }

    [Fact]
    public async Task UpdateProfile_returns_the_public_profile()
    {
        var client = await CreateReadyClientAsync();
        await client.PostAsync("/api/guest/create-session", null);
        await client.PostAsync("/api/guest/attest-age", null);

        var response = await client.PatchAsync(
            "/api/guest/update-profile",
            JsonBody(new GuestProfileUpdate("Maple", "fox"))
        );
        var body = await response.Content.ReadAsStringAsync();
        var profile = ReadProfile(body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(profile);
        Assert.Equal("Maple", profile.Nickname);
        Assert.Equal("fox", profile.AvatarId);
        Assert.True(profile.HasCompletedOnboarding);
        AssertPublicBody(body);
    }

    [Fact]
    public async Task AttestAge_sets_the_flag_and_returns_the_public_profile()
    {
        var client = await CreateReadyClientAsync();
        await client.PostAsync("/api/guest/create-session", null);

        var response = await client.PostAsync("/api/guest/attest-age", null);
        var body = await response.Content.ReadAsStringAsync();
        var profile = ReadProfile(body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(profile);
        Assert.True(profile.AgeAttested);
        AssertPublicBody(body);
    }

    [Fact]
    public async Task AttestAge_rejects_a_missing_cookie()
    {
        var client = await CreateReadyClientAsync();

        var response = await client.PostAsync("/api/guest/attest-age", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_session_and_clears_the_cookie()
    {
        var client = await CreateReadyClientAsync();
        await client.PostAsync("/api/guest/create-session", null);

        var logoutResponse = await client.PostAsync("/api/guest/logout", null);
        var currentResponse = await client.GetAsync("/api/guest/session");
        var setCookie = ReadSetCookie(logoutResponse, GuestSessionCookie.Name);

        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, currentResponse.StatusCode);
        Assert.Contains("expires=", setCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Cors_allows_the_configured_web_origin_with_credentials()
    {
        var client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/guest/csrf");
        request.Headers.Add("Origin", "http://localhost:3000");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "http://localhost:3000",
            Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin"))
        );
        Assert.Equal(
            "true",
            Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials"))
        );
    }

    [Fact]
    public async Task Cors_rejects_an_unknown_origin()
    {
        var client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/guest/csrf");
        request.Headers.Add("Origin", "http://evil.example");

        var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task GetCsrf_sets_an_httponly_cookie_and_returns_the_token()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/guest/csrf");
        var setCookie = ReadSetCookie(response, GuestCsrf.CookieName);
        var token = JsonSerializer.Deserialize<GuestCsrfToken>(
            await response.Content.ReadAsStringAsync(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(token);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=none", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("partitioned", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ReadCookieValue(setCookie, GuestCsrf.CookieName), token.Token);
    }

    [Fact]
    public async Task Responses_include_security_headers()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/guest/csrf");

        Assert.Equal(
            "nosniff",
            Assert.Single(response.Headers.GetValues("X-Content-Type-Options"))
        );
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues("X-Frame-Options")));
        Assert.Equal(
            GuestSecurityHeadersMiddleware.DevelopmentContentSecurityPolicy,
            Assert.Single(response.Headers.GetValues("Content-Security-Policy"))
        );
    }

    [Fact]
    public async Task CreateSession_rate_limits_repeated_creates_from_the_same_client()
    {
        await using var factory = new GuestSessionApiFactory { CreatePermitLimit = 1 };
        var client = await CreateReadyClientAsync(factory);

        var first = await client.PostAsync("/api/guest/create-session", null);
        var second = await client.PostAsync("/api/guest/create-session", null);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Equal("application/problem+json", second.Content.Headers.ContentType?.MediaType);
    }

    private async Task<HttpClient> CreateReadyClientAsync(GuestSessionApiFactory? factory = null)
    {
        var client = (factory ?? _factory).CreateClient();
        return await AttachCsrfAsync(client);
    }

    private static async Task<HttpClient> AttachCsrfAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/guest/csrf");
        var token = JsonSerializer.Deserialize<GuestCsrfToken>(
            await response.Content.ReadAsStringAsync(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(token);
        client.DefaultRequestHeaders.Remove(GuestCsrf.HeaderName);
        client.DefaultRequestHeaders.Add(GuestCsrf.HeaderName, token.Token);
        return client;
    }

    private static StringContent JsonBody(object value) =>
        new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");

    private static GuestProfile? ReadProfile(string body) =>
        JsonSerializer.Deserialize<GuestProfile>(
            body,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );

    private static void AssertPublicBody(string body)
    {
        Assert.DoesNotContain("tokenHash", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("linkedUserId", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"id\"", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("rawToken", body, StringComparison.OrdinalIgnoreCase);
    }

    private static string ReadSetCookie(HttpResponseMessage response, string name)
    {
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var values));
        return Assert.Single(
            values,
            value => value.StartsWith($"{name}=", StringComparison.Ordinal)
        );
    }

    private static string ReadCookieValue(string setCookie, string name)
    {
        var start = name.Length + 1;
        var end = setCookie.IndexOf(';', start);
        return end < 0 ? setCookie[start..] : setCookie[start..end];
    }
}
