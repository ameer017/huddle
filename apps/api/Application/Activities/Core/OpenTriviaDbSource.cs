using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Domain.Activities;

namespace Application.Activities.Core;

public sealed class OpenTriviaDbSource : ITriviaSource
{
    public const string DefaultQuestionsUrl = "https://opentdb.com/api.php";
    public const string DefaultCategoriesUrl = "https://opentdb.com/api_category.php";
    private static readonly TimeSpan CategoryCacheDuration = TimeSpan.FromHours(6);

    private readonly HttpClient _http;
    private readonly ActivitySettings _settings;
    private readonly TriviaCategoryCache _cache;
    private readonly TimeProvider _clock;
    private readonly Random _random;

    public OpenTriviaDbSource(
        HttpClient http,
        ActivitySettings settings,
        TriviaCategoryCache cache,
        TimeProvider clock
    )
    {
        _http = http;
        _settings = settings;
        _cache = cache;
        _clock = clock;
        _random = Random.Shared;
    }

    public async Task<IReadOnlyList<TriviaCategory>> ListCategoriesAsync(
        CancellationToken cancellationToken = default
    )
    {
        var now = _clock.GetUtcNow();
        if (_cache.TryGet(now, out var cached))
        {
            return cached;
        }

        await _cache.WaitAsync(cancellationToken);
        try
        {
            now = _clock.GetUtcNow();
            if (_cache.TryGet(now, out cached))
            {
                return cached;
            }

            var categoriesUrl = CategoriesUrl();
            if (!ActivityOutboundUrl.IsAllowed(categoriesUrl, "opentdb.com"))
            {
                return [];
            }

            OpenTriviaCategoriesResponse? response;
            try
            {
                response = await _http.GetFromJsonAsync<OpenTriviaCategoriesResponse>(
                    categoriesUrl,
                    cancellationToken
                );
            }
            catch (HttpRequestException)
            {
                return [];
            }
            catch (JsonException)
            {
                return [];
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return [];
            }

            var categories = (response?.Categories ?? [])
                .Where(category => category.Id > 0 && !string.IsNullOrWhiteSpace(category.Name))
                .Select(category => new TriviaCategory(category.Id, Decode(category.Name!).Trim()))
                .Where(category =>
                    category.Name.Length > 0
                    && category.Name.Length <= ActivityLimits.MaxTriviaOptionLength
                )
                .ToList();
            if (categories.Count > 0)
            {
                _cache.Set(categories, now.Add(CategoryCacheDuration));
            }

            return categories;
        }
        finally
        {
            _cache.Release();
        }
    }

    public async Task<IReadOnlyList<TriviaQuestion>> DealAsync(
        int count,
        int? categoryId,
        CancellationToken cancellationToken = default
    )
    {
        if (count < 1 || count > ActivityLimits.MaxTriviaFetchCount)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        if (categoryId is <= 0)
        {
            throw new ArgumentException("Category is not valid.", nameof(categoryId));
        }

        var questions = new List<TriviaQuestion>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        OpenTriviaQuestionsResponse? response = null;
        var questionsUrl = QuestionsUrl(count, categoryId);
        if (ActivityOutboundUrl.IsAllowed(questionsUrl, "opentdb.com"))
        {
            try
            {
                response = await _http.GetFromJsonAsync<OpenTriviaQuestionsResponse>(
                    questionsUrl,
                    cancellationToken
                );
            }
            catch (HttpRequestException)
            {
                response = null;
            }
            catch (JsonException)
            {
                response = null;
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                response = null;
            }
        }

        if (response?.ResponseCode == 0)
        {
            foreach (var item in response.Results ?? [])
            {
                if (questions.Count >= count)
                {
                    break;
                }

                if (!TryMap(item, out var question) || !seen.Add(question.Prompt))
                {
                    continue;
                }

                questions.Add(question);
            }
        }

        if (questions.Count < count)
        {
            foreach (var fallback in TriviaCatalog.Deal(count, _random))
            {
                if (questions.Count >= count)
                {
                    break;
                }

                if (seen.Add(fallback.Prompt))
                {
                    questions.Add(fallback);
                }
            }
        }

        if (questions.Count < count)
        {
            throw new InvalidOperationException("Trivia questions are unavailable.");
        }

        return questions;
    }

    private string QuestionsUrl(int count, int? categoryId)
    {
        var url = $"{QuestionsBase()}?amount={count}&type=multiple&encode=url3986";
        return categoryId is int id ? $"{url}&category={id}" : url;
    }

    private string QuestionsBase() =>
        string.IsNullOrWhiteSpace(_settings.TriviaUrl)
            ? DefaultQuestionsUrl
            : _settings.TriviaUrl;

    private string CategoriesUrl() =>
        string.IsNullOrWhiteSpace(_settings.TriviaCategoriesUrl)
            ? DefaultCategoriesUrl
            : _settings.TriviaCategoriesUrl;

    private bool TryMap(OpenTriviaQuestion item, out TriviaQuestion question)
    {
        question = null!;
        if (
            !string.Equals(item.Type, "multiple", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(item.Question)
            || string.IsNullOrWhiteSpace(item.CorrectAnswer)
            || item.IncorrectAnswers is null
            || item.IncorrectAnswers.Count != ActivityLimits.TriviaOptionCount - 1
        )
        {
            return false;
        }

        var prompt = Decode(item.Question).Trim();
        var correct = Decode(item.CorrectAnswer).Trim();
        var incorrect = item.IncorrectAnswers.Select(answer => Decode(answer).Trim()).ToList();
        if (
            prompt.Length == 0
            || correct.Length == 0
            || prompt.Length > ActivityLimits.MaxTriviaPromptLength
            || correct.Length > ActivityLimits.MaxTriviaOptionLength
            || incorrect.Any(answer =>
                string.IsNullOrWhiteSpace(answer)
                || answer.Length > ActivityLimits.MaxTriviaOptionLength
            )
        )
        {
            return false;
        }

        var distinct = incorrect
            .Append(correct)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();
        if (distinct != ActivityLimits.TriviaOptionCount)
        {
            return false;
        }

        var options = incorrect
            .Select(answer => (Text: answer, Correct: false))
            .Append((Text: correct, Correct: true))
            .OrderBy(_ => _random.Next())
            .ToList();
        question = new TriviaQuestion(
            prompt,
            options.Select(option => option.Text).ToList(),
            options.FindIndex(option => option.Correct)
        );
        return question.CorrectIndex >= 0;
    }

    private static string Decode(string value) => Uri.UnescapeDataString(value);

    private sealed record OpenTriviaCategoriesResponse(
        [property: JsonPropertyName("trivia_categories")]
            IReadOnlyList<OpenTriviaCategory>? Categories
    );

    private sealed record OpenTriviaCategory(
        [property: JsonPropertyName("id")] int Id,
        [property: JsonPropertyName("name")] string? Name
    );

    private sealed record OpenTriviaQuestionsResponse(
        [property: JsonPropertyName("response_code")] int ResponseCode,
        [property: JsonPropertyName("results")] IReadOnlyList<OpenTriviaQuestion>? Results
    );

    private sealed record OpenTriviaQuestion(
        [property: JsonPropertyName("type")] string? Type,
        [property: JsonPropertyName("question")] string? Question,
        [property: JsonPropertyName("correct_answer")] string? CorrectAnswer,
        [property: JsonPropertyName("incorrect_answers")] IReadOnlyList<string>? IncorrectAnswers
    );
}
