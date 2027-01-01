namespace Domain.Moderation;

public class ModerationReport
{
    public Guid Id { get; private set; }
    public Guid ReporterGuestSessionId { get; private set; }
    public Guid TargetGuestSessionId { get; private set; }
    public Guid RoomId { get; private set; }
    public ReportReason Reason { get; private set; }
    public string? Details { get; private set; }
    public ReportStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyList<ModerationReportMessage> Context => _context;

    private readonly List<ModerationReportMessage> _context = [];

    public ModerationReport(
        DateTimeOffset now,
        Guid id,
        Guid reporterGuestSessionId,
        Guid targetGuestSessionId,
        Guid roomId,
        ReportReason reason,
        string? details
    )
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Id is empty.", nameof(id));
        }

        if (reporterGuestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Reporter is required.", nameof(reporterGuestSessionId));
        }

        if (targetGuestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Target is required.", nameof(targetGuestSessionId));
        }

        if (roomId == Guid.Empty)
        {
            throw new ArgumentException("Room is required.", nameof(roomId));
        }

        if (reporterGuestSessionId == targetGuestSessionId)
        {
            throw new ArgumentException("A guest cannot report themselves.", nameof(targetGuestSessionId));
        }

        Id = id;
        ReporterGuestSessionId = reporterGuestSessionId;
        TargetGuestSessionId = targetGuestSessionId;
        RoomId = roomId;
        Reason = reason;
        Details = NormalizeDetails(reason, details);
        Status = ReportStatus.Open;
        CreatedAt = now;
    }

    public void CaptureContext(IReadOnlyList<ModerationReportMessage> messages)
    {
        if (_context.Count > 0)
        {
            throw new InvalidOperationException("Report context is already stored.");
        }

        if (messages.Count > ModerationLimits.MaxSnapshotMessages)
        {
            throw new ArgumentException(
                "Report context is limited to nearby messages.",
                nameof(messages)
            );
        }

        foreach (var message in messages)
        {
            if (message.ReportId != Id)
            {
                throw new ArgumentException("Context belongs to another report.", nameof(messages));
            }

            _context.Add(message);
        }
    }

    private ModerationReport()
    {
    }

    public static string? NormalizeDetails(ReportReason reason, string? details)
    {
        var trimmed = string.IsNullOrWhiteSpace(details) ? null : details.Trim();
        if (reason == ReportReason.Other && trimmed is null)
        {
            throw new ArgumentException("Details are required.", nameof(details));
        }

        if (trimmed is null)
        {
            return null;
        }

        if (trimmed.Length > ModerationLimits.MaxDetailsLength)
        {
            throw new ArgumentException("Details must be 1 to 1000 characters.", nameof(details));
        }

        foreach (var character in trimmed)
        {
            if (char.IsControl(character) && character is not ('\n' or '\r' or '\t'))
            {
                throw new ArgumentException("Details contain invalid characters.", nameof(details));
            }
        }

        return trimmed;
    }
}
