using System.Net;
using API.Guests;
using API.Tests.Guests;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Persistence;

namespace API.Tests.Health;

public sealed class ProductionHostTests
{
    [Fact]
    public async Task Production_migrates_sqlite_and_does_not_seed_development_guests()
    {
        await using var factory = new GuestSessionApiFactory { EnvironmentName = "Production" };
        var client = factory.CreateClient();

        var health = await client.GetAsync("/health");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HuddleDbContext>();

        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.False(await db.GuestSessions.AnyAsync(session => session.PublicId == "gst_maple"));
        Assert.Equal(0, await db.GuestSessions.CountAsync());
    }

    [Fact]
    public async Task Production_sets_samesite_none_when_the_proxy_forwards_https()
    {
        await using var factory = new GuestSessionApiFactory { EnvironmentName = "Production" };
        var client = CreateHttpClient(factory);
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/guest/csrf");
        request.Headers.TryAddWithoutValidation("X-Forwarded-Proto", "https");

        var response = await client.SendAsync(request);
        var setCookie = ReadSetCookie(response, GuestCsrf.CookieName);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("samesite=none", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("partitioned", setCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Production_responses_include_a_locked_down_content_security_policy()
    {
        await using var factory = new GuestSessionApiFactory { EnvironmentName = "Production" };
        var client = factory.CreateClient();

        var csrf = await client.GetAsync("/api/guest/csrf");
        var health = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, csrf.StatusCode);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal(
            "nosniff",
            Assert.Single(csrf.Headers.GetValues("X-Content-Type-Options"))
        );
        Assert.Equal("no-referrer", Assert.Single(csrf.Headers.GetValues("Referrer-Policy")));
        Assert.Equal("DENY", Assert.Single(csrf.Headers.GetValues("X-Frame-Options")));
        Assert.Equal(
            GuestSecurityHeadersMiddleware.ProductionContentSecurityPolicy,
            Assert.Single(csrf.Headers.GetValues("Content-Security-Policy"))
        );
        Assert.Equal(
            GuestSecurityHeadersMiddleware.ProductionContentSecurityPolicy,
            Assert.Single(health.Headers.GetValues("Content-Security-Policy"))
        );
        Assert.DoesNotContain(
            "unsafe-eval",
            Assert.Single(csrf.Headers.GetValues("Content-Security-Policy")),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task Production_health_does_not_redirect_when_the_proxy_forwards_https()
    {
        await using var factory = new GuestSessionApiFactory { EnvironmentName = "Production" };
        var client = CreateHttpClient(factory);
        var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.TryAddWithoutValidation("X-Forwarded-Proto", "https");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Production_keeps_samesite_lax_on_plain_http()
    {
        await using var factory = new GuestSessionApiFactory { EnvironmentName = "Production" };
        var client = CreateHttpClient(factory);

        var response = await client.GetAsync("/api/guest/csrf");
        var setCookie = ReadSetCookie(response, GuestCsrf.CookieName);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("samesite=lax", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("partitioned", setCookie, StringComparison.OrdinalIgnoreCase);
    }

    private static HttpClient CreateHttpClient(GuestSessionApiFactory factory) =>
        factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("http://localhost"),
                AllowAutoRedirect = false,
                HandleCookies = true,
            }
        );

    private static string ReadSetCookie(HttpResponseMessage response, string name)
    {
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var values));
        return Assert.Single(
            values,
            value => value.StartsWith($"{name}=", StringComparison.Ordinal)
        );
    }
}
