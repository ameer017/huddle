using Application.Chat.Core;
using Application.Guests.Core;
using Application.Moderation.Core;
using Domain.Guests;
using Domain.Moderation;
using Domain.Rooms;

namespace Application.Moderation.Command;

public sealed class ReportParticipant
{
    private readonly IModerationStore _moderation;
    private readonly GuestSessionLookup _sessions;
    private readonly SharedRoom _shared;
    private readonly ChatHistory _history;
    private readonly IGuestSessionStore _guests;
    private readonly AuditWriter _audit;
    private readonly TimeProvider _clock;

    public ReportParticipant(
        IModerationStore moderation,
        GuestSessionLookup sessions,
        SharedRoom shared,
        ChatHistory history,
        IGuestSessionStore guests,
        AuditWriter audit,
        TimeProvider clock
    )
    {
        _moderation = moderation;
        _sessions = sessions;
        _shared = shared;
        _history = history;
        _guests = guests;
        _audit = audit;
        _clock = clock;
    }

    public async Task ExecuteAsync(
        string? rawToken,
        ReportRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var (room, target) = await _shared.RequireAsync(
            guest,
            request.RoomPublicId,
            request.GuestPublicId,
            cancellationToken
        );
        var existing = await _moderation.GetReportAsync(
            guest.Id,
            target.Id,
            room.Id,
            cancellationToken
        );
        if (existing is not null)
        {
            return;
        }

        var reason = ReportReasons.Parse(request.Reason);
        var now = _clock.GetUtcNow();
        var report = new ModerationReport(
            now,
            Guid.NewGuid(),
            guest.Id,
            target.Id,
            room.Id,
            reason,
            request.Details
        );
        report.CaptureContext(await SnapshotNearbyChatAsync(report.Id, room, now, cancellationToken));
        await _moderation.AddReportAsync(report, cancellationToken);
        await _audit.WriteAsync(guest.Id, AuditActions.Report, target.Id, room.Id, cancellationToken);
        await _moderation.SaveChangesAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<ModerationReportMessage>> SnapshotNearbyChatAsync(
        Guid reportId,
        Room room,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var retained = await _history.PruneAndListAsync(room, now, cancellationToken);
        var nearby = retained.TakeLast(ModerationLimits.MaxSnapshotMessages).ToList();
        var snapshot = new List<ModerationReportMessage>();
        foreach (var message in nearby)
        {
            var sender = await _guests.GetByIdAsync(message.SenderGuestSessionId, cancellationToken);
            if (sender?.Nickname is null)
            {
                continue;
            }

            snapshot.Add(
                new ModerationReportMessage(
                    Guid.NewGuid(),
                    reportId,
                    snapshot.Count,
                    sender.PublicId,
                    sender.Nickname,
                    message.Body,
                    message.CreatedAt
                )
            );
        }

        return snapshot;
    }
}
