using System.Text.Json;

namespace Domain.Activities;

public static class ActivityJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T Deserialize<T>(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException("Activity state is missing.");
        }

        return JsonSerializer.Deserialize<T>(json, Options)
            ?? throw new InvalidOperationException("Activity state is invalid.");
    }
}
