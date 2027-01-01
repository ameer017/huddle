using Domain.Moderation;
using Domain.Rooms;

namespace Domain.Tests.Moderation;

public class ModerationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Report_rejects_self_target_and_requires_details_for_other()
    {
        var reporter = Guid.Parse("11111111-1111-4111-8111-111111111101");
        var target = Guid.Parse("11111111-1111-4111-8111-111111111102");
        var room = Guid.Parse("22222222-2222-4222-8222-222222222201");

        var self = Assert.Throws<ArgumentException>(() =>
            new ModerationReport(Now, Guid.NewGuid(), reporter, reporter, room, ReportReason.Spam, null)
        );
        var other = Assert.Throws<ArgumentException>(() =>
            new ModerationReport(Now, Guid.NewGuid(), reporter, target, room, ReportReason.Other, "  ")
        );
        var report = new ModerationReport(
            Now,
            Guid.NewGuid(),
            reporter,
            target,
            room,
            ReportReason.Spam,
            "  Repeated the same line.  "
        );

        Assert.Equal("A guest cannot report themselves. (Parameter 'targetGuestSessionId')", self.Message);
        Assert.Equal("Details are required. (Parameter 'details')", other.Message);
        Assert.Equal("Repeated the same line.", report.Details);
        Assert.Equal(ReportStatus.Open, report.Status);
        Assert.Empty(report.Context);
    }

    [Fact]
    public void Report_keeps_captured_chat_context()
    {
        var reporter = Guid.Parse("11111111-1111-4111-8111-111111111101");
        var target = Guid.Parse("11111111-1111-4111-8111-111111111102");
        var room = Guid.Parse("22222222-2222-4222-8222-222222222201");
        var report = new ModerationReport(
            Now,
            Guid.NewGuid(),
            reporter,
            target,
            room,
            ReportReason.Harassment,
            null
        );
        var line = new ModerationReportMessage(
            Guid.NewGuid(),
            report.Id,
            0,
            "gst_rio",
            "Rio",
            "you are awful",
            Now
        );

        report.CaptureContext([line]);

        Assert.Equal("you are awful", Assert.Single(report.Context).Body);
        Assert.Throws<InvalidOperationException>(() => report.CaptureContext([line]));
    }

    [Fact]
    public void Block_and_mute_reject_self_targets()
    {
        var guest = Guid.Parse("11111111-1111-4111-8111-111111111101");
        var room = Guid.Parse("22222222-2222-4222-8222-222222222201");

        Assert.Throws<ArgumentException>(() => new UserBlock(Now, Guid.NewGuid(), guest, guest));
        Assert.Throws<ArgumentException>(() =>
            new UserMute(Now, Guid.NewGuid(), room, guest, guest)
        );
    }

    [Fact]
    public void Host_mute_marks_an_active_participant()
    {
        var participant = new RoomParticipant(
            Now,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            RoomRole.Member
        );

        participant.Mute();

        Assert.True(participant.IsMuted);
    }
}
