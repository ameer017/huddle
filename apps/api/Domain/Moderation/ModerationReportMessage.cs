using Domain.Chat;

namespace Domain.Moderation;

public class ModerationReportMessage
{
    public Guid Id { get; private set; }
    public Guid ReportId { get; private set; }
    public int Sequence { get; private set; }
    public string SenderPublicId { get; private set; }
    public string SenderNickname { get; private set; }
    public string Body { get; private set; }
    public DateTimeOffset SentAt { get; private set; }

    public ModerationReportMessage(
        Guid id,
        Guid reportId,
        int sequence,
        string senderPublicId,
        string senderNickname,
        string body,
        DateTimeOffset sentAt
    )
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Id is empty.", nameof(id));
        }

        if (reportId == Guid.Empty)
        {
            throw new ArgumentException("Report is required.", nameof(reportId));
        }

        if (sequence < 0)
        {
            throw new ArgumentException("Sequence is invalid.", nameof(sequence));
        }

        Id = id;
        ReportId = reportId;
        Sequence = sequence;
        SenderPublicId = NormalizePublicId(senderPublicId);
        SenderNickname = NormalizeNickname(senderNickname);
        Body = Message.NormalizeBody(body);
        SentAt = sentAt;
    }

    private ModerationReportMessage()
    {
        SenderPublicId = null!;
        SenderNickname = null!;
        Body = null!;
    }

    private static string NormalizePublicId(string senderPublicId)
    {
        var trimmed = senderPublicId?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new ArgumentException("Sender is required.", nameof(senderPublicId));
        }

        return trimmed;
    }

    private static string NormalizeNickname(string senderNickname)
    {
        var trimmed = senderNickname?.Trim() ?? string.Empty;
        if (trimmed.Length is < 3 or > 20)
        {
            throw new ArgumentException("Nickname must be 3 to 20 characters.", nameof(senderNickname));
        }

        return trimmed;
    }
}
