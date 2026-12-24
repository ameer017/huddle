using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace API.Health;

public static class HealthResponseWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";

        var payload = new HealthResponse(
            report.Status.ToString(),
            report.Entries.ToDictionary(
                entry => entry.Key,
                entry => new HealthCheckResponse(entry.Value.Status.ToString()),
                StringComparer.Ordinal
            )
        );

        return context.Response.WriteAsync(JsonSerializer.Serialize(payload, SerializerOptions));
    }

    private sealed record HealthResponse(
        string Status,
        IReadOnlyDictionary<string, HealthCheckResponse> Checks
    );

    private sealed record HealthCheckResponse(string Status);
}
