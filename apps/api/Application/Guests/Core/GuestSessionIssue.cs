namespace Application.Guests.Core;

public sealed record GuestSessionIssue(GuestProfile Guest, string? RawToken);
