using Application.Chat.Core;
using Application.Guests.Core;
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
    private readonly ChatHistory _history;
    private readonly TimeProvider _clock;

    public SendRoomMessage(
        IMessageStore messages,
        GuestSessionLookup sessions,
        RoomAccess access,
        ChatHistory history,
        TimeProvider clock
    )
    {
        _messages = messages;
        _sessions = sessions;
        _access = access;
        _history = history;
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

        await _history.PruneAndListAsync(room, now, cancellationToken);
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
