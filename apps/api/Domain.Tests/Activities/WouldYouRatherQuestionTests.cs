using Domain.Activities;

namespace Domain.Tests.Activities;

public class WouldYouRatherQuestionTests
{
    [Fact]
    public void Parse_splits_the_api_question_into_two_options()
    {
        var parsed = WouldYouRatherQuestion.TryParse(
            "Would you rather have a real fire and no television or have a huge television and no fireplace?",
            out var prompt
        );

        Assert.True(parsed);
        Assert.Equal(
            "Would you rather have a real fire and no television or have a huge television and no fireplace?",
            prompt.Prompt
        );
        Assert.Equal("have a real fire and no television", prompt.OptionA);
        Assert.Equal("have a huge television and no fireplace", prompt.OptionB);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Pick one")]
    [InlineData("Would you rather stay in")]
    public void Parse_rejects_questions_that_are_not_two_options(string? question)
    {
        Assert.False(WouldYouRatherQuestion.TryParse(question, out _));
    }

    [Fact]
    public void Parse_rejects_overlong_questions()
    {
        var question = "Would you rather " + new string('a', 200) + " or " + new string('b', 200) + "?";

        Assert.False(WouldYouRatherQuestion.TryParse(question, out _));
    }
}
