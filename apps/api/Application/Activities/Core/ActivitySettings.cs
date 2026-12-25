using Domain.Activities;

namespace Application.Activities.Core;

public sealed class ActivitySettings
{
    public bool WorkerEnabled { get; init; } = true;
    public TimeSpan WorkerInterval { get; init; } = TimeSpan.FromMilliseconds(500);
    public string WouldYouRatherUrl { get; init; } = DumbApisWouldYouRatherSource.DefaultUrl;
    public string TriviaUrl { get; init; } = OpenTriviaDbSource.DefaultQuestionsUrl;
    public string TriviaCategoriesUrl { get; init; } = OpenTriviaDbSource.DefaultCategoriesUrl;
    public ActivityTiming Timing { get; init; } = new();
}
