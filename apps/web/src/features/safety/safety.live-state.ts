import type { LiveRoom } from "@/features/rooms/rooms.live-state";

/**
 * Takes someone out of what this guest sees, the way the API does after a block or mute:
 * their messages, typing, presence and seat in the list all go. The seat count stays, since they still hold the seat.
 */
export function hideGuest(room: LiveRoom, publicId: string): LiveRoom {
  return {
    ...room,
    participants: room.participants.filter((person) => person.publicId !== publicId),
    presence: room.presence.filter((person) => person.publicId !== publicId),
    typing: room.typing.filter((person) => person.publicId !== publicId),
    messages: room.messages.filter((message) => message.senderPublicId !== publicId),
    notices: room.notices.filter((notice) => notice.guest.publicId !== publicId),
  };
}

/** After the host removes someone: gone from the lists, and their seat is free. Their messages stay for everyone else. */
export function removeFromRoom(room: LiveRoom, publicId: string): LiveRoom {
  const wasMember = room.participants.some((person) => person.publicId === publicId);
  return {
    ...room,
    room: { ...room.room, occupancy: wasMember ? Math.max(0, room.room.occupancy - 1) : room.room.occupancy },
    participants: room.participants.filter((person) => person.publicId !== publicId),
    presence: room.presence.filter((person) => person.publicId !== publicId),
    typing: room.typing.filter((person) => person.publicId !== publicId),
  };
}
