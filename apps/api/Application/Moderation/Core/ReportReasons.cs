using Domain.Moderation;

namespace Application.Moderation.Core;

public static class ReportReasons
{
    public static ReportReason Parse(string? reason)
    {
        return reason?.Trim().ToLowerInvariant() switch
        {
            "harassment" => ReportReason.Harassment,
            "hate" => ReportReason.Hate,
            "sexual-content" => ReportReason.SexualContent,
            "spam" => ReportReason.Spam,
            "impersonation" => ReportReason.Impersonation,
            "other" => ReportReason.Other,
            _ => throw new ArgumentException("Reason is invalid.", nameof(reason)),
        };
    }
}
