import { parseChatMessage, parsePresenceGuest, type ChatMessage, type PresenceGuest, type RoomSnapshot } from "./rooms.api";

/** A line in the feed the app writes itself ("Swift Puffin wandered in"). The API keeps no history of these. */
export type RoomNotice = { id: string; kind: "joined" | "left"; guest: PresenceGuest; at: string };

/** Everything the room screen shows: the API's snapshot plus this tab's notices. */
export type LiveRoom = RoomSnapshot & { notices: RoomNotice[] };

export function fromSnapshot(snapshot: RoomSnapshot, previous?: LiveRoom): LiveRoom {
  const pending = (previous?.messages ?? []).filter(
    (message) => message.pendingId && !snapshot.messages.some((confirmed) => confirmed.senderPublicId === message.senderPublicId && confirmed.body === message.body),
  );
  return { ...snapshot, messages: [...snapshot.messages, ...pending], notices: previous?.notices ?? [] };
}

const sameMessage = (a: ChatMessage, b: ChatMessage) => a.senderPublicId === b.senderPublicId && a.createdAt === b.createdAt && a.body === b.body;

const withoutTyping = (room: LiveRoom, senderPublicId: string) => room.typing.filter((guest) => guest.publicId !== senderPublicId);

/** Shows a message immediately, before the server has stamped it. */
export function addPendingMessage(room: LiveRoom, message: ChatMessage): LiveRoom {
  if (!message.pendingId) return room;
  return { ...room, messages: [...room.messages, message], typing: withoutTyping(room, message.senderPublicId) };
}

/** Drops a pending message that never made it to the server. */
export function dropPendingMessage(room: LiveRoom, pendingId: string): LiveRoom {
  return { ...room, messages: room.messages.filter((message) => message.pendingId !== pendingId) };
}

/** Adds a message once, even if it arrives both as the reply to sending and as a broadcast. */
export function addMessage(room: LiveRoom, raw: unknown): LiveRoom {
  const message = parseChatMessage(raw);
  if (!message || room.messages.some((existing) => sameMessage(existing, message))) return room;
  const pendingIndex = room.messages.findIndex((existing) => existing.pendingId && existing.senderPublicId === message.senderPublicId && existing.body === message.body);
  const messages = pendingIndex >= 0 ? room.messages.map((existing, index) => (index === pendingIndex ? message : existing)) : [...room.messages, message];
  return { ...room, messages, typing: withoutTyping(room, message.senderPublicId) };
}

/** Reads a PresenceChanged event: who, and whether they joined or left. */
export function readPresenceEvent(raw: unknown): { guest: PresenceGuest; state: "joined" | "left" } | null {
  if (typeof raw !== "object" || raw === null) return null;
  const guest = parsePresenceGuest(raw);
  const state = (raw as Record<string, unknown>).state;
  if (!guest || (state !== "joined" && state !== "left")) return null;
  return { guest, state };
}

export function addNotice(room: LiveRoom, kind: RoomNotice["kind"], guest: PresenceGuest, at: string): LiveRoom {
  return { ...room, notices: [...room.notices, { id: `${kind}-${guest.publicId}-${at}`, kind, guest, at }] };
}

/**
 * Someone joined or left the room's live connection.
 * "joined" also adds a newcomer to the member list (and a seat), so the list stays right without asking the API again.
 * "left" can mean a dropped connection or really leaving (the API sends the same event), so it only marks them away;
 * the screen asks the API for the room again to get the seats right.
 * Pass `notice: false` to change the lists without writing a line in the feed.
 */
export function applyPresence(room: LiveRoom, raw: unknown, now: Date = new Date(), { notice = true }: { notice?: boolean } = {}): LiveRoom {
  const event = readPresenceEvent(raw);
  if (!event) return room;
  const { guest, state } = event;
  const at = now.toISOString();
  const others = room.presence.filter((person) => person.publicId !== guest.publicId);

  let next: LiveRoom;
  if (state === "left") {
    next = { ...room, presence: others, typing: room.typing.filter((person) => person.publicId !== guest.publicId) };
  } else {
    const isMember = room.participants.some((person) => person.publicId === guest.publicId);
    const participants = isMember ? room.participants : [...room.participants, { ...guest, role: "member" as const, joinedAt: at }];
    const occupancy = isMember ? room.room.occupancy : Math.min(room.room.capacity, room.room.occupancy + 1);
    next = { ...room, room: { ...room.room, occupancy }, participants, presence: [...others, guest] };
  }
  return notice ? addNotice(next, state, guest, at) : next;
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
    ...room.messages.map((message, index) => ({ at: Date.parse(message.createdAt), item: { type: "message" as const, message, key: message.pendingId ?? `m-${index}-${message.createdAt}` } })),
    ...room.notices.map((notice) => ({ at: Date.parse(notice.at), item: { type: "notice" as const, notice, key: notice.id } })),
  ];
  return timed.sort((a, b) => a.at - b.at).map(({ item }) => item);
}
