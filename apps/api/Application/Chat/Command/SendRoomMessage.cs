using Application.Chat.Core;
using Application.Guests.Core;
using Application.Moderation.Core;
using Application.Rooms.Core;
using Domain.Chat;
using Domain.Guests;
using Domain.Rooms;

namespace Application.Chat.Command;

public sealed class SendRoomMessage
{
    private readonly IMessageStore _messages;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomAccess _access;
    private readonly RoomSafety _safety;
    private readonly TimeProvider _clock;

    public SendRoomMessage(
        IMessageStore messages,
        GuestSessionLookup sessions,
        RoomAccess access,
        RoomSafety safety,
        TimeProvider clock
    )
    {
        _messages = messages;
        _sessions = sessions;
        _access = access;
        _safety = safety;
        _clock = clock;
    }

    public async Task<ChatMessageView> ExecuteAsync(
        string? rawToken,
        string publicId,
        string? body,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var (room, membership) = await _access.RequireMembershipAsync(
            publicId,
            guest,
            cancellationToken
        );
        var now = _clock.GetUtcNow();
        if (!room.IsActive(now))
        {
            throw new RoomNotJoinableException();
        }

        if (
            membership.IsMuted
            || await _safety.IsHostMutedAsync(room.Id, guest.Id, cancellationToken)
        )
        {
            throw new RoomMutedException();
        }

        if (guest.Nickname is null || guest.AvatarId is null)
        {
            throw new GuestOnboardingRequiredException();
        }

        var message = new Message(now, Guid.NewGuid(), room.Id, guest.Id, body ?? string.Empty);
        await _messages.AddAsync(message, cancellationToken);
        await _messages.SaveChangesAsync(cancellationToken);

        return new ChatMessageView(
            guest.PublicId,
            guest.Nickname,
            guest.AvatarId,
            message.Body,
            message.CreatedAt
        );
    }
}
