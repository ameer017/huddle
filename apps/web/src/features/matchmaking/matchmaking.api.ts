import { isGuestApiError, isRecord, readJson, send, sendProtected, type ApiOptions } from "@/features/guest/guest.api";
import type { ActivityId } from "@/features/activities/activities.catalog";
import type { Locale } from "@/internationalization/internationalization.config";

/** The API gives up on a search after this long. */
export const QUEUE_TTL_MS = 120_000;
/** After this long the API also accepts a smaller group than asked for. */
export const SMALLER_GROUP_WAIT_MS = 20_000;
/** A dropped connection keeps your place for this long. */
export const DISCONNECT_GRACE_MS = 15_000;

export type TicketStatus = "queued" | "matched" | "cancelled" | "expired" | "declined";
export type MatchMode = "quick" | "custom";

/** Someone waiting in the same queue, as the API describes them. */
export type MatchWaitingGuest = { publicId: string; nickname: string; avatarId: string };

/** A guest's search, as the API describes it. Interests are left out: the matcher doesn't use them. */
export type MatchTicket = {
  status: TicketStatus;
  mode: MatchMode;
  activity: ActivityId;
  preferredGroupSize: number | null;
  language: Locale | null;
  expiresAt: string;
  matchedAt: string | null;
  roomPublicId: string | null;
  waiting: MatchWaitingGuest[];
};

export type CustomMatchInput = { activity: ActivityId; groupSize: number; language: Locale };

/**
 * Why a matchmaking request failed.
 * - unauthorized: the guest session is gone (401)
 * - conflict: the ticket can't do that now, e.g. leaving the queue after a match (409)
 * - unavailable: the matchmaker is down, nothing was queued (503)
 * - invalid: the API refused what we sent (400)
 * - rateLimited: too many searches in a short time (429)
 * - unreachable / server: no answer, or any other answer
 */
export type MatchErrorKind = "unauthorized" | "conflict" | "unavailable" | "invalid" | "rateLimited" | "unreachable" | "server";

export class MatchApiError extends Error {
  readonly kind: MatchErrorKind;
  readonly status?: number;

  constructor(kind: MatchErrorKind, status?: number) {
    super(`Matchmaking request failed: ${kind}${status ? ` (HTTP ${status})` : ""}`);
    this.name = "MatchApiError";
    this.kind = kind;
    this.status = status;
  }
}

export function isMatchApiError(error: unknown, kind?: MatchErrorKind): error is MatchApiError {
  return error instanceof MatchApiError && (kind === undefined || error.kind === kind);
}

function failure(status: number): MatchApiError {
  if (status === 401 || status === 403) return new MatchApiError("unauthorized", status);
  if (status === 409) return new MatchApiError("conflict", status);
  if (status === 503) return new MatchApiError("unavailable", status);
  if (status === 400) return new MatchApiError("invalid", status);
  if (status === 429) return new MatchApiError("rateLimited", status);
  return new MatchApiError("server", status);
}

async function guard<T>(run: () => Promise<T>): Promise<T> {
  try {
    return await run();
  } catch (error) {
    if (isGuestApiError(error, "unreachable")) throw new MatchApiError("unreachable");
    if (isGuestApiError(error)) throw new MatchApiError("server", error.status);
    throw error;
  }
}

const statuses: readonly TicketStatus[] = ["queued", "matched", "cancelled", "expired", "declined"];
const activityIds: readonly ActivityId[] = ["trivia", "would-you-rather", "impostor"];
const languages: readonly Locale[] = ["en", "fr", "pt", "es", "ar"];
const optional = <T>(value: unknown, check: (value: unknown) => value is T): value is T | null | undefined => value === null || value === undefined || check(value);
const isString = (value: unknown): value is string => typeof value === "string";
const isNumber = (value: unknown): value is number => typeof value === "number" && Number.isFinite(value);
/** A string the browser can read as a point in time, so durations from it are never NaN. */
const isTimestamp = (value: unknown): value is string => typeof value === "string" && Number.isFinite(Date.parse(value));

export function parseMatchTicket(body: unknown): MatchTicket | null {
  if (!isRecord(body)) return null;
  const { status, mode, activity, preferredGroupSize, language, expiresAt, matchedAt, roomPublicId, waiting } = body;
  if (!statuses.includes(status as TicketStatus) || (mode !== "quick" && mode !== "custom")) return null;
  if (!activityIds.includes(activity as ActivityId) || !isTimestamp(expiresAt)) return null;
  if (!optional(preferredGroupSize, isNumber) || !optional(matchedAt, isTimestamp) || !optional(roomPublicId, isString) || !optional(language, isString)) return null;
  const guests = parseWaiting(waiting);
  if (!guests) return null;
  return {
    status: status as TicketStatus,
    mode,
    activity: activity as ActivityId,
    preferredGroupSize: preferredGroupSize ?? null,
    language: languages.includes(language as Locale) ? (language as Locale) : null,
    expiresAt,
    matchedAt: matchedAt ?? null,
    roomPublicId: roomPublicId ?? null,
    waiting: guests,
  };
}

function parseWaiting(value: unknown): MatchWaitingGuest[] | null {
  if (value === null || value === undefined) return [];
  if (!Array.isArray(value)) return null;
  const guests: MatchWaitingGuest[] = [];
  for (const item of value) {
    if (!isRecord(item) || !isString(item.publicId) || !isString(item.nickname) || !isString(item.avatarId)) return null;
    guests.push({ publicId: item.publicId, nickname: item.nickname, avatarId: item.avatarId });
  }
  return guests;
}

function ticketFrom(status: number, ok: boolean, body: unknown): MatchTicket {
  if (!ok) throw failure(status);
  const ticket = parseMatchTicket(body);
  if (!ticket) throw new MatchApiError("server", status);
  return ticket;
}

async function post(baseUrl: string, path: string, payload: unknown, options: ApiOptions): Promise<MatchTicket> {
  const { response, body } = await sendProtected(
    baseUrl,
    path,
    { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(payload) },
    options,
  );
  return ticketFrom(response.status, response.ok, body);
}

/** Joins the queue for a game. If this guest already has a search going, the API returns that one instead. */
export function startQuickMatch(baseUrl: string, activity: ActivityId, options: ApiOptions = {}): Promise<MatchTicket> {
  return guard(() => post(baseUrl, "/api/matchmaking/quick", { activity }, options));
}

/** Joins the queue with a group size and language as well. */
export function startCustomMatch(baseUrl: string, input: CustomMatchInput, options: ApiOptions = {}): Promise<MatchTicket> {
  return guard(() => post(baseUrl, "/api/matchmaking/custom", input, options));
}

/** This guest's open search (queued or matched), or null when there is none. */
export function fetchCurrentTicket(baseUrl: string, options: ApiOptions = {}): Promise<MatchTicket | null> {
  return guard(async () => {
    const response = await send(`${baseUrl}/api/matchmaking/tickets/current`, { method: "GET" }, options);
    if (response.status === 404) return null;
    return ticketFrom(response.status, response.ok, await readJson(response));
  });
}

async function remove(baseUrl: string, path: string, method: "DELETE" | "POST", options: ApiOptions): Promise<void> {
  const { response } = await sendProtected(baseUrl, path, { method }, options);
  // Nothing to leave counts as done.
  if (!response.ok && response.status !== 404) throw failure(response.status);
}

/** Leaves the queue. A 409 means a match already formed: leave the room instead. */
export function leaveQueue(baseUrl: string, options: ApiOptions = {}): Promise<void> {
  return guard(() => remove(baseUrl, "/api/matchmaking/tickets/current", "DELETE", options));
}

/** Turns down a match that just formed, so the guest can search again. */
export function declineMatch(baseUrl: string, options: ApiOptions = {}): Promise<void> {
  return guard(() => remove(baseUrl, "/api/matchmaking/tickets/current/decline", "POST", options));
}
