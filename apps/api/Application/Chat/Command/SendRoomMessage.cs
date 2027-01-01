using Application.Chat.Core;
using Application.Guests.Core;
using Application.Rooms.Core;
using Domain.Chat;
using Domain.Guests;
using Domain.Moderation;
using Domain.Rooms;

namespace Application.Chat.Command;

public sealed class SendRoomMessage
{
    private readonly IMessageStore _messages;
    private readonly IModerationStore _moderation;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomAccess _access;
    private readonly TimeProvider _clock;

    public SendRoomMessage(
        IMessageStore messages,
        IModerationStore moderation,
        GuestSessionLookup sessions,
        RoomAccess access,
        TimeProvider clock
    )
    {
        _messages = messages;
        _moderation = moderation;
        _sessions = sessions;
        _access = access;
        _clock = clock;
    }

    public async Task<SentMessage> ExecuteAsync(
        string? rawToken,
        string publicId,
        string? body,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var (room, _) = await _access.RequireMembershipAsync(publicId, guest, cancellationToken);
        var now = _clock.GetUtcNow();
        if (!room.IsActive(now))
        {
            throw new RoomNotJoinableException();
        }

        if (guest.Nickname is null || guest.AvatarId is null)
        {
            throw new GuestOnboardingRequiredException();
        }

        var message = new Message(now, Guid.NewGuid(), room.Id, guest.Id, body ?? string.Empty);
        await _messages.AddAsync(message, cancellationToken);
        await _messages.SaveChangesAsync(cancellationToken);

        var view = new ChatMessageView(
            guest.PublicId,
            guest.Nickname,
            guest.AvatarId,
            message.Body,
            message.CreatedAt
        );
        var recipients = await _moderation.ListRecipientPublicIdsAsync(
            room.Id,
            guest.Id,
            cancellationToken
        );
        return new SentMessage(view, recipients);
    }
}
