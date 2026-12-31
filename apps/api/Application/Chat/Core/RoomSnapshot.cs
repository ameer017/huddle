using Application.Rooms.Core;
using Domain.Chat;

namespace Application.Chat.Core;

public sealed record RoomSnapshot(
    RoomSummary Room,
    IReadOnlyList<RoomParticipantView> Participants,
    IReadOnlyList<ChatMessageView> Messages,
    IReadOnlyList<PresenceGuest> Presence,
    IReadOnlyList<PresenceGuest> Typing,
    bool IsMuted
);
