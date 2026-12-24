using System.Text;
using API.Health;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace API.Tests.Health;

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
                    data: null
                ),
                ["sqlite"] = new(
                    HealthStatus.Unhealthy,
                    description: "SQLite is unavailable.",
                    duration: TimeSpan.FromMilliseconds(2),
                    exception: new InvalidOperationException(
                        "Data Source=Huddle.db;Password=secret"
                    ),
                    data: null
                ),
                ["redis"] = new(
                    HealthStatus.Healthy,
                    description: null,
                    duration: TimeSpan.FromMilliseconds(1),
                    exception: null,
                    data: null
                ),
            },
            TimeSpan.FromMilliseconds(4)
        );

        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await HealthResponseWriter.WriteAsync(context, report);

        context.Response.Body.Position = 0;
        var json = await new StreamReader(context.Response.Body, Encoding.UTF8).ReadToEndAsync();

        Assert.Contains("\"status\":\"Unhealthy\"", json);
        Assert.Contains("\"sqlite\":{\"status\":\"Unhealthy\"}", json);
        Assert.Contains("\"redis\":{\"status\":\"Healthy\"}", json);
        Assert.Contains("\"api\":{\"status\":\"Healthy\"}", json);
        Assert.DoesNotContain("Password=secret", json);
        Assert.DoesNotContain("SQLite is unavailable.", json);
        Assert.DoesNotContain("InvalidOperationException", json);
    }
}
