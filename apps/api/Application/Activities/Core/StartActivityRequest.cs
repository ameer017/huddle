namespace Application.Activities.Core;

public sealed record StartActivityRequest(string? Activity, int? Category = null);
