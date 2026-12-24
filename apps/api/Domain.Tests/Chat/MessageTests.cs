using Domain.Chat;

namespace Domain.Tests.Chat;

public class MessageTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid MessageId = Guid.Parse("33333333-3333-4333-8333-333333333301");
    private static readonly Guid RoomId = Guid.Parse("22222222-2222-4222-8222-222222222201");
    private static readonly Guid SenderId = Guid.Parse("11111111-1111-4111-8111-111111111101");

    [Fact]
    public void Constructor_stores_a_trimmed_body_and_server_timestamp()
    {
        var message = new Message(Now, MessageId, RoomId, SenderId, "  hello room  ");

        Assert.Equal(MessageId, message.Id);
        Assert.Equal(RoomId, message.RoomId);
        Assert.Equal(SenderId, message.SenderGuestSessionId);
        Assert.Equal("hello room", message.Body);
        Assert.Equal(Now, message.CreatedAt);
        Assert.Null(message.DeletedAt);
        Assert.True(message.IsVisible);
    }

    [Fact]
    public void Constructor_rejects_a_blank_body()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new Message(Now, MessageId, RoomId, SenderId, "   ")
        );

        Assert.Equal("body", error.ParamName);
    }

    [Fact]
    public void Constructor_rejects_a_body_over_500_characters()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new Message(Now, MessageId, RoomId, SenderId, new string('a', 501))
        );

        Assert.Equal("Message must be 1 to 500 characters. (Parameter 'body')", error.Message);
    }

    [Fact]
    public void Constructor_accepts_a_500_character_body()
    {
        var message = new Message(Now, MessageId, RoomId, SenderId, new string('a', 500));

        Assert.Equal(500, message.Body.Length);
    }

    [Fact]
    public void Constructor_rejects_control_characters()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new Message(Now, MessageId, RoomId, SenderId, "hello\u0001room")
        );

        Assert.Equal("body", error.ParamName);
    }
}
