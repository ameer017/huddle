namespace Application.Moderation.Core;

public sealed record ReportRequest(
    string? GuestPublicId,
    string? RoomPublicId,
    string? Reason,
    string? Details
);
