import { isGuestApiError, isRecord, readJson, send, sendProtected, type ApiOptions } from "@/features/guest/guest.api";

/** Room limits the API enforces. The web app checks them first so people get a quick answer. */
export const ROOM_TITLE_MAX = 60;
export const ROOM_CAPACITY_MIN = 2;
export const ROOM_CAPACITY_MAX = 16;
export const ROOM_DEFAULT_CAPACITY = { public: 12, private: 8 } as const;
export const MESSAGE_MAX = 500;

export type RoomType = "public" | "private" | "matched";
export type RoomStatus = "active" | "closed" | "expired";

export type RoomSummary = {
  publicId: string;
  title: string;
  type: RoomType;
  capacity: number;
  occupancy: number;
  status: RoomStatus;
  expiresAt: string;
};

/** What creating a room, or reissuing a private invite, returns. The raw token comes back this once. */
export type CreatedRoom = RoomSummary & { invitationToken: string | null };

export type RoomParticipant = { publicId: string; nickname: string; avatarId: string; role: "host" | "member"; joinedAt: string };

export type ChatMessage = { senderPublicId: string; nickname: string; avatarId: string; body: string; createdAt: string; pendingId?: string };

/** Someone connected to the room right now (the API's presence list). */
export type PresenceGuest = { publicId: string; nickname: string; avatarId: string };

/** Everything the room screen needs, from the live connection. Sent again after every reconnect. */
export type RoomSnapshot = {
  room: RoomSummary;
  participants: RoomParticipant[];
  messages: ChatMessage[];
  presence: PresenceGuest[];
  typing: PresenceGuest[];
  /** The host has muted this guest. Only ever about the guest who asked. */
  isMuted: boolean;
};

export type CreateRoomInput = { title: string; type: "public" | "private"; capacity: number };

/**
 * Why a room request failed.
 * - unauthorized: the guest session is gone (401)
 * - notFound: no such room, or a private room this guest isn't in, or an invite that doesn't work (404)
 * - forbidden: the API refused this guest (403)
 * - full: every seat is taken (409 "Room is full.")
 * - unavailable: the room closed or expired (other 409)
 * - invalid: the API refused what we sent (400)
 * - rateLimited: too many requests in a short time (429)
 * - muted: the host muted this guest, so they can't send here (403 "You are muted in this room.")
 * - banned: the host removed this guest, so they can't come back in (403 "You cannot join this room.")
 * - unreachable / server: no answer, or any other answer
 */
export type RoomErrorKind = "unauthorized" | "notFound" | "forbidden" | "full" | "unavailable" | "invalid" | "rateLimited" | "muted" | "banned" | "unreachable" | "server";

export class RoomApiError extends Error {
  readonly kind: RoomErrorKind;
  readonly status?: number;

  constructor(kind: RoomErrorKind, status?: number) {
    super(`Room request failed: ${kind}${status ? ` (HTTP ${status})` : ""}`);
    this.name = "RoomApiError";
    this.kind = kind;
    this.status = status;
  }
}

export function isRoomApiError(error: unknown, kind?: RoomErrorKind): error is RoomApiError {
  return error instanceof RoomApiError && (kind === undefined || error.kind === kind);
}

export function roomFailure(status: number, body: unknown): RoomApiError {
  const title = isRecord(body) && typeof body.title === "string" ? body.title : "";
  if (status === 401) return new RoomApiError("unauthorized", status);
  if (status === 403) return new RoomApiError(/muted/i.test(title) ? "muted" : /cannot join/i.test(title) ? "banned" : "forbidden", status);
  if (status === 404) return new RoomApiError("notFound", status);
  if (status === 409) {
    return new RoomApiError(/full/i.test(title) ? "full" : "unavailable", status);
  }
  if (status === 400) return new RoomApiError("invalid", status);
  if (status === 429) return new RoomApiError("rateLimited", status);
  return new RoomApiError("server", status);
}

/** The shared request helpers report "unreachable" as a guest error; rooms use their own kinds. */
export async function guard<T>(run: () => Promise<T>): Promise<T> {
  try {
    return await run();
  } catch (error) {
    if (isGuestApiError(error, "unreachable")) throw new RoomApiError("unreachable");
    if (isGuestApiError(error)) throw new RoomApiError("server", error.status);
    throw error;
  }
}

const str = (value: unknown): value is string => typeof value === "string";
const num = (value: unknown): value is number => typeof value === "number" && Number.isFinite(value);

export function parseRoomSummary(body: unknown): RoomSummary | null {
  if (!isRecord(body)) return null;
  const { publicId, title, type, capacity, occupancy, status, expiresAt } = body;
  if (!str(publicId) || !str(title) || !str(type) || !num(capacity) || !num(occupancy) || !str(status) || !str(expiresAt)) return null;
  if (type !== "public" && type !== "private" && type !== "matched") return null;
  if (status !== "active" && status !== "closed" && status !== "expired") return null;
  return { publicId, title, type, capacity, occupancy, status, expiresAt };
}

export function parsePresenceGuest(body: unknown): PresenceGuest | null {
  if (!isRecord(body) || !str(body.publicId) || !str(body.nickname) || !str(body.avatarId)) return null;
  return { publicId: body.publicId, nickname: body.nickname, avatarId: body.avatarId };
}

export function parseChatMessage(body: unknown): ChatMessage | null {
  if (!isRecord(body)) return null;
  const { senderPublicId, nickname, avatarId, body: text, createdAt } = body;
  if (!str(senderPublicId) || !str(nickname) || !str(avatarId) || !str(text) || !str(createdAt)) return null;
  return { senderPublicId, nickname, avatarId, body: text, createdAt };
}

function parseParticipant(body: unknown): RoomParticipant | null {
  if (!isRecord(body)) return null;
  const { publicId, nickname, avatarId, role, joinedAt } = body;
  if (!str(publicId) || !str(nickname) || !str(avatarId) || !str(joinedAt) || (role !== "host" && role !== "member")) return null;
  return { publicId, nickname, avatarId, role, joinedAt };
}

function parseList<T>(value: unknown, parse: (item: unknown) => T | null): T[] | null {
  if (!Array.isArray(value)) return null;
  const items = value.map(parse);
  return items.every((item): item is T => item !== null) ? items : null;
}

export function parseRoomSnapshot(body: unknown): RoomSnapshot | null {
  if (!isRecord(body)) return null;
  const room = parseRoomSummary(body.room);
  const participants = parseList(body.participants, parseParticipant);
  const messages = parseList(body.messages, parseChatMessage);
  const presence = parseList(body.presence, parsePresenceGuest);
  const typing = parseList(body.typing, parsePresenceGuest);
  if (!room || !participants || !messages || !presence || !typing) return null;
  return { room, participants, messages, presence, typing, isMuted: body.isMuted === true };
}

function summaryFrom(response: Response, body: unknown): RoomSummary {
  if (!response.ok) throw roomFailure(response.status, body);
  const room = parseRoomSummary(body);
  if (!room) throw new RoomApiError("server", response.status);
  return room;
}

async function listRooms(baseUrl: string, path: string, options: ApiOptions): Promise<RoomSummary[]> {
  const response = await send(`${baseUrl}${path}`, { method: "GET" }, options);
  const body = await readJson(response);
  if (!response.ok) throw roomFailure(response.status, body);
  const rooms = parseList(body, parseRoomSummary);
  if (!rooms) throw new RoomApiError("server", response.status);
  return rooms;
}

function createdFrom(response: Response, body: unknown): CreatedRoom {
  const room = summaryFrom(response, body);
  const token = isRecord(body) && str(body.invitationToken) && body.invitationToken !== "" ? body.invitationToken : null;
  return { ...room, invitationToken: token };
}

/** Active public rooms. Private rooms never show up here. */
export function listPublicRooms(baseUrl: string, options: ApiOptions = {}): Promise<RoomSummary[]> {
  return guard(() => listRooms(baseUrl, "/api/rooms", options));
}

/** Active rooms this guest already belongs to, including private ones. */
export function listMyRooms(baseUrl: string, options: ApiOptions = {}): Promise<RoomSummary[]> {
  return guard(() => listRooms(baseUrl, "/api/rooms/mine", options));
}

export function createRoom(baseUrl: string, input: CreateRoomInput, options: ApiOptions = {}): Promise<CreatedRoom> {
  return guard(async () => {
    const { response, body } = await sendProtected(
      baseUrl,
      "/api/rooms",
      { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(input) },
      options,
    );
    return createdFrom(response, body);
  });
}

/** The private-room host mints a new invite. The previous token stops working. */
export function reissueInvitation(baseUrl: string, publicId: string, options: ApiOptions = {}): Promise<CreatedRoom> {
  return guard(async () => {
    const { response, body } = await sendProtected(baseUrl, `/api/rooms/${encodeURIComponent(publicId)}/invitations`, { method: "POST" }, options);
    return createdFrom(response, body);
  });
}

/** Joins a public room. Joining one you're already in is fine. */
export function joinPublicRoom(baseUrl: string, publicId: string, options: ApiOptions = {}): Promise<RoomSummary> {
  return guard(async () => {
    const { response, body } = await sendProtected(baseUrl, `/api/rooms/${encodeURIComponent(publicId)}/join`, { method: "POST" }, options);
    return summaryFrom(response, body);
  });
}

/** Joins a private room with an invite. The token goes in the body, never in the request path. */
export function joinInvitation(baseUrl: string, token: string, options: ApiOptions = {}): Promise<RoomSummary> {
  return guard(async () => {
    const { response, body } = await sendProtected(
      baseUrl,
      "/api/invitations/join",
      { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ token }) },
      options,
    );
    return summaryFrom(response, body);
  });
}

async function postNoContent(baseUrl: string, path: string, options: ApiOptions, payload?: unknown): Promise<void> {
  const init: RequestInit = payload === undefined ? { method: "POST" } : { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(payload) };
  const { response, body } = await sendProtected(baseUrl, path, init, options);
  if (!response.ok) throw roomFailure(response.status, body);
}

/** A POST that sends JSON and expects no content back, with the room error kinds. */
export function postRoomAction(baseUrl: string, path: string, payload: unknown, options: ApiOptions = {}): Promise<void> {
  return guard(() => postNoContent(baseUrl, path, options, payload));
}

/** Leaves a room. Leaving one that's already gone counts as done. */
export function leaveRoom(baseUrl: string, publicId: string, options: ApiOptions = {}): Promise<void> {
  return guard(async () => {
    try {
      await postNoContent(baseUrl, `/api/rooms/${encodeURIComponent(publicId)}/leave`, options);
    } catch (error) {
      if (isRoomApiError(error, "notFound") || isRoomApiError(error, "unavailable")) return;
      throw error;
    }
  });
}

/** The host closes a private room for everyone. */
export function closeRoom(baseUrl: string, publicId: string, options: ApiOptions = {}): Promise<void> {
  return guard(() => postNoContent(baseUrl, `/api/rooms/${encodeURIComponent(publicId)}/close`, options));
}
