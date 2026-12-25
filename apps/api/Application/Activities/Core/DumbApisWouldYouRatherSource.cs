using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Domain.Activities;

namespace Application.Activities.Core;

public sealed class DumbApisWouldYouRatherSource : IWouldYouRatherSource
{
    public const string DefaultUrl = "https://dumbapis.com/would-you-rather";

    private readonly HttpClient _http;
    private readonly string _url;

    public DumbApisWouldYouRatherSource(HttpClient http, ActivitySettings settings)
    {
        _http = http;
        _url = string.IsNullOrWhiteSpace(settings.WouldYouRatherUrl)
            ? DefaultUrl
            : settings.WouldYouRatherUrl;
    }

    public async Task<IReadOnlyList<WouldYouRatherPrompt>> DealAsync(
        int count,
        CancellationToken cancellationToken = default
    )
    {
        if (count < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        var prompts = new List<WouldYouRatherPrompt>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var attempts = 0;
        var maxAttempts = count * 4;
        var canFetch = ActivityOutboundUrl.IsAllowed(_url, "dumbapis.com");

        while (canFetch && prompts.Count < count && attempts < maxAttempts)
        {
            attempts++;
            WouldYouRatherQuestionResponse? response;
            try
            {
                response = await _http.GetFromJsonAsync<WouldYouRatherQuestionResponse>(
                    _url,
                    cancellationToken
                );
            }
            catch (HttpRequestException)
            {
                break;
            }
            catch (JsonException)
            {
                break;
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                break;
            }

            if (
                !WouldYouRatherQuestion.TryParse(response?.Question, out var prompt)
                || !seen.Add(prompt.Prompt)
            )
            {
                continue;
            }

            prompts.Add(prompt);
        }

        if (prompts.Count < count)
        {
            foreach (var fallback in WouldYouRatherCatalog.Deal(count, Random.Shared))
            {
                if (prompts.Count >= count)
                {
                    break;
                }

                if (seen.Add(fallback.Prompt))
                {
                    prompts.Add(fallback);
                }
            }
        }

        if (prompts.Count < count)
        {
            throw new InvalidOperationException("Would You Rather prompts are unavailable.");
        }

        return prompts;
    }

    private sealed record WouldYouRatherQuestionResponse(
        [property: JsonPropertyName("question")] string? Question
    );
}
