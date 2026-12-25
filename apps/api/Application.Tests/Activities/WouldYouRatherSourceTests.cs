using System.Net;
using System.Text;
using Application.Activities.Core;
using Domain.Activities;

namespace Application.Tests.Activities;

public class WouldYouRatherSourceTests
{
    [Fact]
    public async Task Deal_parses_distinct_questions_from_the_api()
    {
        var handler = new StubHandler(
            """{"question":"Would you rather have a real fire and no television or have a huge television and no fireplace?"}""",
            """{"question":"Would you rather have a real fire and no television or have a huge television and no fireplace?"}""",
            """{"question":"Would you rather be able to fix any bicycle or be able to tune any piano?"}"""
        );
        var source = new DumbApisWouldYouRatherSource(new HttpClient(handler), new ActivitySettings());

        var prompts = await source.DealAsync(2);

        Assert.Equal(2, prompts.Count);
        Assert.Equal("have a real fire and no television", prompts[0].OptionA);
        Assert.Equal("have a huge television and no fireplace", prompts[0].OptionB);
        Assert.Equal("be able to fix any bicycle", prompts[1].OptionA);
        Assert.Equal("be able to tune any piano", prompts[1].OptionB);
        Assert.Equal(3, handler.Calls);
    }

    [Fact]
    public async Task Deal_falls_back_to_the_local_catalog_when_the_api_fails()
    {
        var handler = new StubHandler();
        var source = new DumbApisWouldYouRatherSource(new HttpClient(handler), new ActivitySettings());

        var prompts = await source.DealAsync(5);

        Assert.Equal(5, prompts.Count);
        Assert.All(prompts, prompt => Assert.Contains(prompt, WouldYouRatherCatalog.Prompts));
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Queue<string> _bodies;

        public StubHandler(params string[] bodies)
        {
            _bodies = new Queue<string>(bodies);
        }

        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Calls++;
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
