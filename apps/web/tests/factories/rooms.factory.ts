import { vi } from "vitest";
import type { ChatMessage, PresenceGuest, RoomParticipant, RoomSnapshot, RoomSummary } from "@/features/rooms/rooms.api";
import type { RoomConnection } from "@/features/rooms/rooms.hub";
import { fromSnapshot, type LiveRoom } from "@/features/rooms/rooms.live-state";
import { buildJsonResponse } from "./http.factory";
import { CSRF_TOKEN } from "./guest.factory";

/** An open public room with three people in it. */
export function buildRoomSummary(overrides: Partial<RoomSummary> = {}): RoomSummary {
  return {
    publicId: "room_late",
    title: "Late night chat",
    type: "public",
    capacity: 12,
    occupancy: 3,
    status: "active",
    expiresAt: new Date(Date.now() + 18 * 60 * 60 * 1000).toISOString(),
    ...overrides,
  };
}

export function buildPresenceGuest(overrides: Partial<PresenceGuest> = {}): PresenceGuest {
  return { publicId: "gst_owl", nickname: "Night Owl", avatarId: "owl", ...overrides };
}

export function buildParticipant(overrides: Partial<RoomParticipant> = {}): RoomParticipant {
  return { publicId: "gst_owl", nickname: "Night Owl", avatarId: "owl", role: "member", joinedAt: "2026-12-24T20:00:00Z", ...overrides };
}

export function buildChatMessage(overrides: Partial<ChatMessage> = {}): ChatMessage {
  return { senderPublicId: "gst_owl", nickname: "Night Owl", avatarId: "owl", body: "Hey!", createdAt: "2026-12-24T20:05:00Z", ...overrides };
}

/** You (gst_test, the guest factory's default) and Night Owl, the host, both connected. */
export function buildRoomSnapshot(overrides: Partial<RoomSnapshot> = {}): RoomSnapshot {
  const me = { publicId: "gst_test", nickname: "Calm Otter", avatarId: "fox" };
  const owl = buildPresenceGuest();
  return {
    room: buildRoomSummary({ occupancy: 2 }),
    participants: [buildParticipant({ role: "host" }), buildParticipant({ ...me, joinedAt: "2026-12-24T20:01:00Z" })],
    messages: [buildChatMessage()],
    presence: [owl, me],
    typing: [],
    isMuted: false,
    ...overrides,
  };
}

export function buildLiveRoom(overrides: Partial<RoomSnapshot> = {}): LiveRoom {
  return fromSnapshot(buildRoomSnapshot(overrides));
}

/**
 * A stand-in for the chat connection. `emit` plays a server event, `drop` and `restore` play a dropped and
 * recovered connection, and `invoke` answers from `handlers` (JoinRoom returns the snapshot by default).
 */
export function buildFakeConnection({ snapshot = buildRoomSnapshot(), handlers = {} as Record<string, (...args: unknown[]) => unknown> } = {}) {
  const events = new Map<string, (...args: unknown[]) => void>();
  const lifecycle: { reconnecting?: () => void; reconnected?: () => void; close?: (error?: Error) => void } = {};
  const invoke = vi.fn(async (method: string, ...args: unknown[]) => {
    const handler = handlers[method];
    if (handler) return handler(...args);
    if (method === "JoinRoom" || method === "GetSnapshot") return snapshot;
    if (method === "SendMessage") return buildChatMessage({ senderPublicId: "gst_test", nickname: "Calm Otter", avatarId: "fox", body: String(args[1]), createdAt: new Date().toISOString() });
    return undefined;
  });
  const connection: RoomConnection = {
    start: vi.fn(async () => undefined),
    stop: vi.fn(async () => undefined),
    invoke,
    on: (event, handler) => void events.set(event, handler),
    off: (event) => void events.delete(event),
    onReconnecting: (handler) => void (lifecycle.reconnecting = handler),
    onReconnected: (handler) => void (lifecycle.reconnected = handler),
    onClose: (handler) => void (lifecycle.close = handler),
  };
  return {
    connection,
    invoke,
    connect: vi.fn(() => connection),
    emit: (event: string, ...args: unknown[]) => events.get(event)?.(...args),
    drop: () => lifecycle.reconnecting?.(),
    restore: () => lifecycle.reconnected?.(),
    lose: () => lifecycle.close?.(new Error("Connection lost")),
  };
}

/** The API's answer for each failing status, as moderation and join requests get them. */
const problemTitles: Record<number, string> = {
  403: "Room access is denied.",
  404: "Participant was not found.",
  429: "Too many requests.",
  500: "Server error.",
};

/**
 * A fetch for the room endpoints. Only what the room tests need: the CSRF token, lists, joining, leaving, reissuing,
 * and the safety actions (report, block, mute, and the host's remove and mute), which answer `moderationStatus` (blocks answer `blockStatus`, the same unless set).
 */
export function buildRoomsApiFactory({
  rooms = [buildRoomSummary()] as RoomSummary[],
  mine = [] as RoomSummary[],
  joinStatus = 200,
  invitationToken = "tok_reissued",
  moderationStatus = 204,
  blockStatus = undefined as number | undefined,
} = {}) {
  return vi.fn(async (input: RequestInfo | URL, init: RequestInit = {}) => {
    const url = new URL(String(input));
    const method = init.method ?? "GET";
    if (url.pathname === "/api/guest/csrf") return buildJsonResponse(200, { token: CSRF_TOKEN });
    if (method === "GET" && url.pathname === "/api/presence") return buildJsonResponse(200, []);
    if (method === "POST" && url.pathname === "/api/presence/heartbeat") return new Response(null, { status: 204 });
    if (method === "GET" && url.pathname === "/api/rooms") return buildJsonResponse(200, rooms);
    if (method === "GET" && url.pathname === "/api/rooms/mine") return buildJsonResponse(200, mine);
    if (method === "POST" && /^\/api\/(reports|blocks|mutes)$|\/(kick|mute)$/.test(url.pathname)) {
      const status = url.pathname === "/api/blocks" ? (blockStatus ?? moderationStatus) : moderationStatus;
      if (status === 204) return new Response(null, { status: 204 });
      return buildJsonResponse(status, { title: problemTitles[status] ?? "Error", status });
    }
    if (method === "POST" && /\/join$/.test(url.pathname)) {
      if (joinStatus === 409) return buildJsonResponse(409, { title: "Room is full.", status: 409 });
      if (joinStatus === 403) return buildJsonResponse(403, { title: "You cannot join this room.", status: 403 });
      if (joinStatus === 404) return buildJsonResponse(404, { title: "Room was not found.", status: 404 });
      return buildJsonResponse(200, rooms[0] ?? mine[0] ?? buildRoomSummary());
    }
    if (method === "GET" && /\/activity$/.test(url.pathname)) return buildJsonResponse(404, { title: "Activity was not found.", status: 404 });
    if (method === "POST" && /\/leave$/.test(url.pathname)) return new Response(null, { status: 204 });
    if (method === "POST" && /\/close$/.test(url.pathname)) return new Response(null, { status: 204 });
    if (method === "POST" && /\/invitations$/.test(url.pathname)) {
      const publicId = url.pathname.split("/")[3] ?? "room_late";
      const room = [...mine, ...rooms].find((item) => item.publicId === publicId) ?? buildRoomSummary({ publicId, type: "private" });
      return buildJsonResponse(200, { ...room, invitationToken });
    }
    return buildJsonResponse(404, { title: "Not found", status: 404 });
  });
}
