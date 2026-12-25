namespace Domain.Activities;

public static class WouldYouRatherQuestion
{
    private const string Prefix = "Would you rather ";

    public static bool TryParse(string? question, out WouldYouRatherPrompt prompt)
    {
        prompt = null!;
        if (string.IsNullOrWhiteSpace(question))
        {
            return false;
        }

        var text = question.Trim();
        if (text.Length > ActivityLimits.MaxWouldYouRatherPromptLength)
        {
            return false;
        }
        if (!text.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var body = text[Prefix.Length..].Trim().TrimEnd('?').Trim();
        var split = body.IndexOf(" or ", StringComparison.OrdinalIgnoreCase);
        if (split <= 0 || split + 4 >= body.Length)
        {
            return false;
        }

        var optionA = body[..split].Trim();
        var optionB = body[(split + 4)..].Trim();
        if (
            optionA.Length == 0
            || optionB.Length == 0
            || optionA.Length > ActivityLimits.MaxWouldYouRatherOptionLength
            || optionB.Length > ActivityLimits.MaxWouldYouRatherOptionLength
        )
        {
            return false;
        }

        prompt = new WouldYouRatherPrompt(text, optionA, optionB);
        return true;
    }
}
