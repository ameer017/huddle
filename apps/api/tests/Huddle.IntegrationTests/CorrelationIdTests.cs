using Huddle.Api.Middleware;

namespace Huddle.IntegrationTests;

public sealed class CorrelationIdTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public CorrelationIdTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Request_keeps_a_client_correlation_id_within_the_length_limit()
    {
        var client = _factory.CreateClient();
        var clientCorrelationId = new string('a', CorrelationIdMiddleware.MaxLength);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, clientCorrelationId);

        var response = await client.SendAsync(request);

        Assert.Equal(clientCorrelationId, GetCorrelationId(response));
    }

    [Fact]
    public async Task Request_replaces_a_correlation_id_that_exceeds_the_length_limit()
    {
        var client = _factory.CreateClient();
        var oversizedCorrelationId = new string('a', CorrelationIdMiddleware.MaxLength + 1);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, oversizedCorrelationId);

        var response = await client.SendAsync(request);
        var assignedCorrelationId = GetCorrelationId(response);

        Assert.NotEqual(oversizedCorrelationId, assignedCorrelationId);
        Assert.Equal(32, assignedCorrelationId.Length);
    }

    [Fact]
    public async Task Request_generates_a_correlation_id_when_the_header_is_missing()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health/live");
        var assignedCorrelationId = GetCorrelationId(response);

        Assert.Equal(32, assignedCorrelationId.Length);
    }

    private static string GetCorrelationId(HttpResponseMessage response)
    {
        Assert.True(response.Headers.TryGetValues(CorrelationIdMiddleware.HeaderName, out var values));
        return Assert.Single(values);
    }
}
