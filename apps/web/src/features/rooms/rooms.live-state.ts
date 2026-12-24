import { parseChatMessage, parsePresenceGuest, type ChatMessage, type PresenceGuest, type RoomSnapshot } from "./rooms.api";

/** A line in the feed the app writes itself ("Swift Puffin wandered in"). The API keeps no history of these. */
export type RoomNotice = { id: string; kind: "joined" | "left"; guest: PresenceGuest; at: string };

/** Everything the room screen shows: the API's snapshot plus this tab's notices. */
export type LiveRoom = RoomSnapshot & { notices: RoomNotice[] };

export function fromSnapshot(snapshot: RoomSnapshot, previous?: LiveRoom): LiveRoom {
  return { ...snapshot, notices: previous?.notices ?? [] };
}

const sameMessage = (a: ChatMessage, b: ChatMessage) => a.senderPublicId === b.senderPublicId && a.createdAt === b.createdAt && a.body === b.body;

/** Adds a message once, even if it arrives both as the reply to sending and as a broadcast. */
export function addMessage(room: LiveRoom, raw: unknown): LiveRoom {
  const message = parseChatMessage(raw);
  if (!message || room.messages.some((existing) => sameMessage(existing, message))) return room;
  // Whoever sent it has stopped typing.
  const typing = room.typing.filter((guest) => guest.publicId !== message.senderPublicId);
  return { ...room, messages: [...room.messages, message], typing };
}

/**
 * Someone joined or left the room's live connection.
 * "joined" also adds a newcomer to the member list (and a seat), so the list stays right without asking the API again.
 */
export function applyPresence(room: LiveRoom, raw: unknown, now: Date = new Date()): LiveRoom {
  if (typeof raw !== "object" || raw === null) return room;
  const guest = parsePresenceGuest(raw);
  const state = (raw as Record<string, unknown>).state;
  if (!guest || (state !== "joined" && state !== "left")) return room;

  const at = now.toISOString();
  const notice: RoomNotice = { id: `${state}-${guest.publicId}-${at}`, kind: state, guest, at };
  const others = room.presence.filter((person) => person.publicId !== guest.publicId);

  if (state === "left") {
    return { ...room, presence: others, typing: room.typing.filter((person) => person.publicId !== guest.publicId), notices: [...room.notices, notice] };
  }

  const isMember = room.participants.some((person) => person.publicId === guest.publicId);
  const participants = isMember ? room.participants : [...room.participants, { ...guest, role: "member" as const, joinedAt: at }];
  const occupancy = isMember ? room.room.occupancy : Math.min(room.room.capacity, room.room.occupancy + 1);
  return { ...room, room: { ...room.room, occupancy }, participants, presence: [...others, guest], notices: [...room.notices, notice] };
}

export function applyTyping(room: LiveRoom, raw: unknown): LiveRoom {
  if (typeof raw !== "object" || raw === null) return room;
  const guest = parsePresenceGuest(raw);
  const typing = (raw as Record<string, unknown>).typing;
  if (!guest || typeof typing !== "boolean") return room;
  const others = room.typing.filter((person) => person.publicId !== guest.publicId);
  return { ...room, typing: typing ? [...others, guest] : others };
}

export function removeTyping(room: LiveRoom, publicId: string): LiveRoom {
  return { ...room, typing: room.typing.filter((person) => person.publicId !== publicId) };
}

/** A feed item: a message or a notice, in time order. */
export type FeedItem = { type: "message"; message: ChatMessage; key: string } | { type: "notice"; notice: RoomNotice; key: string };

export function buildFeed(room: LiveRoom): FeedItem[] {
  const timed: { at: number; item: FeedItem }[] = [
    ...room.messages.map((message, index) => ({ at: Date.parse(message.createdAt), item: { type: "message" as const, message, key: `m-${index}-${message.createdAt}` } })),
    ...room.notices.map((notice) => ({ at: Date.parse(notice.at), item: { type: "notice" as const, notice, key: notice.id } })),
  ];
  return timed.sort((a, b) => a.at - b.at).map(({ item }) => item);
}
