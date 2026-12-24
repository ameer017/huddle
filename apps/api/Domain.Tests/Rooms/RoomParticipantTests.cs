using Domain.Rooms;

namespace Domain.Tests.Rooms;

public class RoomParticipantTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Leave_stamps_left_at_once()
    {
        var participant = CreateParticipant();

        participant.Leave(Now);
        participant.Leave(Now.AddMinutes(1));

        Assert.False(participant.IsActive);
        Assert.Equal(Now, participant.LeftAt);
    }

    [Fact]
    public void MakeHost_rejects_a_departed_participant()
    {
        var participant = CreateParticipant();
        participant.Leave(Now);

        var error = Assert.Throws<InvalidOperationException>(() => participant.MakeHost());

        Assert.Equal("Participant is not active.", error.Message);
    }

    private static RoomParticipant CreateParticipant() =>
        new(
            Now,
            Guid.Parse("33333333-3333-4333-8333-333333333301"),
            Guid.Parse("22222222-2222-4222-8222-222222222201"),
            Guid.Parse("11111111-1111-4111-8111-111111111101"),
            RoomRole.Member
        );
}
