using System.Text;
using Huddle.Api.Health;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Huddle.UnitTests;

public sealed class HealthResponseWriterTests
{
    [Fact]
    public async Task WriteAsync_reports_each_dependency_separately_without_exception_details()
    {
        var report = new HealthReport(
            new Dictionary<string, HealthReportEntry>
            {
                ["api"] = new(
                    HealthStatus.Healthy,
                    description: null,
                    duration: TimeSpan.FromMilliseconds(1),
                    exception: null,
                    data: null),
                ["postgres"] = new(
                    HealthStatus.Unhealthy,
                    description: "PostgreSQL is unavailable.",
                    duration: TimeSpan.FromMilliseconds(2),
                    exception: new InvalidOperationException("Host=localhost;Password=secret"),
                    data: null),
                ["redis"] = new(
                    HealthStatus.Healthy,
                    description: null,
                    duration: TimeSpan.FromMilliseconds(1),
                    exception: null,
                    data: null)
            },
            TimeSpan.FromMilliseconds(4));

        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await HealthResponseWriter.WriteAsync(context, report);

        context.Response.Body.Position = 0;
        var json = await new StreamReader(context.Response.Body, Encoding.UTF8).ReadToEndAsync();

        Assert.Contains("\"status\":\"Unhealthy\"", json);
        Assert.Contains("\"postgres\":{\"status\":\"Unhealthy\"}", json);
        Assert.Contains("\"redis\":{\"status\":\"Healthy\"}", json);
        Assert.Contains("\"api\":{\"status\":\"Healthy\"}", json);
        Assert.DoesNotContain("Password=secret", json);
        Assert.DoesNotContain("PostgreSQL is unavailable.", json);
        Assert.DoesNotContain("InvalidOperationException", json);
    }
}
