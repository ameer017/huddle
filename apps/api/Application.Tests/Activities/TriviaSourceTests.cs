using System.Net;
using System.Text;
using Application.Activities.Core;
using Domain.Activities;

namespace Application.Tests.Activities;

public class TriviaSourceTests
{
    [Fact]
    public async Task Deal_maps_opentdb_questions_and_keeps_the_correct_index()
    {
        var handler = new StubHandler(
            """
            {"response_code":0,"results":[{"type":"multiple","question":"What%20is%20the%20atomic%20number%20of%20Uranium%3F","correct_answer":"92","incorrect_answers":["235","17","167"]},{"type":"multiple","question":"Which%20country%20has%20the%20Union%20Jack%20in%20its%20flag%3F","correct_answer":"New%20Zealand","incorrect_answers":["South%20Africa","Canada","Hong%20Kong"]}]}
            """
        );
        var source = CreateSource(handler);

        var questions = await source.DealAsync(2, 17);

        Assert.Equal(2, questions.Count);
        Assert.Equal("What is the atomic number of Uranium?", questions[0].Prompt);
        Assert.Equal(4, questions[0].Options.Count);
        Assert.Equal("92", questions[0].Options[questions[0].CorrectIndex]);
        Assert.Equal("New Zealand", questions[1].Options[questions[1].CorrectIndex]);
        Assert.Contains("category=17", handler.LastUrl);
        Assert.Contains("type=multiple", handler.LastUrl);
        Assert.Contains("encode=url3986", handler.LastUrl);
    }

    [Fact]
    public async Task ListCategories_decodes_the_live_category_names()
    {
        var handler = new StubHandler(
            """{"trivia_categories":[{"id":17,"name":"Science & Nature"},{"id":18,"name":"Science: Computers"}]}"""
        );
        var source = CreateSource(handler);

        var categories = await source.ListCategoriesAsync();
        var cached = await source.ListCategoriesAsync();

        Assert.Equal(2, categories.Count);
        Assert.Equal(17, categories[0].Id);
        Assert.Equal("Science & Nature", categories[0].Name);
        Assert.Equal(categories, cached);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Deal_rejects_questions_with_duplicate_options()
    {
        var handler = new StubHandler(
            """
            {"response_code":0,"results":[{"type":"multiple","question":"Duplicate%3F","correct_answer":"Same","incorrect_answers":["Same","Other","Third"]}]}
            """
        );
        var source = CreateSource(handler);

        var questions = await source.DealAsync(1, null);

        Assert.Single(questions);
        Assert.Contains(questions[0], TriviaCatalog.Questions);
    }

    [Fact]
    public async Task Deal_falls_back_to_the_local_catalog_when_the_api_fails()
    {
        var source = CreateSource(new StubHandler());

        var questions = await source.DealAsync(5, null);

        Assert.Equal(5, questions.Count);
        Assert.All(questions, question => Assert.Contains(question, TriviaCatalog.Questions));
    }

    private static OpenTriviaDbSource CreateSource(StubHandler handler) =>
        new(
            new HttpClient(handler),
            new ActivitySettings(),
            new TriviaCategoryCache(),
            TimeProvider.System
        );

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Queue<string> _bodies;

        public StubHandler(params string[] bodies)
        {
            _bodies = new Queue<string>(bodies);
        }

        public int Calls { get; private set; }
        public string LastUrl { get; private set; } = "";

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Calls++;
            LastUrl = request.RequestUri?.ToString() ?? "";
            if (_bodies.Count == 0)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            }

            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(_bodies.Dequeue(), Encoding.UTF8, "application/json"),
                }
            );
        }
    }
}
