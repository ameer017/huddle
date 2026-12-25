namespace Domain.Activities;

public static class ActivityModuleCatalog
{
    public static readonly IReadOnlyList<IActivityModule> All =
    [
        new WouldYouRatherModule(),
        new TriviaModule(),
        new ImpostorModule(),
    ];

    public static IActivityModule Require(string slug)
    {
        var module = All.FirstOrDefault(item =>
            string.Equals(item.Slug, slug, StringComparison.OrdinalIgnoreCase)
        );
        return module ?? throw new InvalidOperationException("Activity is not available.");
    }
}
