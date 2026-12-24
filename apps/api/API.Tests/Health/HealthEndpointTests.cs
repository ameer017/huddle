using System.Net;
using System.Text.Json;
using API.Tests.Guests;

namespace API.Tests.Health;

public sealed class HealthEndpointTests : IClassFixture<GuestSessionApiFactory>
{
    private readonly GuestSessionApiFactory _factory;

    public HealthEndpointTests(GuestSessionApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Health_reports_api_sqlite_and_redis_separately()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Healthy", document.RootElement.GetProperty("status").GetString());
        Assert.Equal(
            "Healthy",
            document
                .RootElement.GetProperty("checks")
                .GetProperty("api")
                .GetProperty("status")
                .GetString()
        );
        Assert.Equal(
            "Healthy",
            document
                .RootElement.GetProperty("checks")
                .GetProperty("sqlite")
                .GetProperty("status")
                .GetString()
        );
        Assert.Equal(
            "Healthy",
            document
                .RootElement.GetProperty("checks")
                .GetProperty("redis")
                .GetProperty("status")
                .GetString()
        );
        Assert.DoesNotContain("Password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("connectionString", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Health_returns_503_when_redis_is_unavailable_without_leaking_secrets()
    {
        await using var factory = new GuestSessionApiFactory
        {
            RedisConnectionString = "localhost:1,password=super-secret,abortConnect=false",
        };
        var client = factory.CreateClient();

        var response = await client.GetAsync("/health");
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", document.RootElement.GetProperty("status").GetString());
        Assert.Equal(
            "Healthy",
            document
                .RootElement.GetProperty("checks")
                .GetProperty("api")
                .GetProperty("status")
                .GetString()
        );
        Assert.Equal(
            "Healthy",
            document
                .RootElement.GetProperty("checks")
                .GetProperty("sqlite")
                .GetProperty("status")
                .GetString()
        );
        Assert.Equal(
            "Unhealthy",
            document
                .RootElement.GetProperty("checks")
                .GetProperty("redis")
                .GetProperty("status")
                .GetString()
        );
        Assert.DoesNotContain("super-secret", json, StringComparison.Ordinal);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Health_allows_the_configured_web_origin()
    {
        var client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("Origin", "http://localhost:3000");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "http://localhost:3000",
            Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin"))
        );
    }
}
