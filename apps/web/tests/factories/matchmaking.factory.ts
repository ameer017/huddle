import { vi } from "vitest";
import type { MatchTicket } from "@/features/matchmaking/matchmaking.api";
import { buildJsonResponse } from "./http.factory";
import { CSRF_TOKEN } from "./guest.factory";

/** A Quick Match search for Trivia Battle that started `startedSecondsAgo` seconds ago. */
export function buildMatchTicket({ startedSecondsAgo = 5, ...overrides }: Partial<MatchTicket> & { startedSecondsAgo?: number } = {}): MatchTicket {
  return {
    status: "queued",
    mode: "quick",
    activity: "trivia",
    preferredGroupSize: null,
    language: null,
    expiresAt: new Date(Date.now() - startedSecondsAgo * 1_000 + 120_000).toISOString(),
    matchedAt: null,
    roomPublicId: null,
    waiting: [],
    ...overrides,
  };
}

/** The same search after a group formed into room_match. */
export function buildMatchedTicket(overrides: Partial<MatchTicket> = {}): MatchTicket {
  return buildMatchTicket({ status: "matched", matchedAt: new Date().toISOString(), roomPublicId: "room_match", ...overrides });
}

/**
 * A fetch for the matchmaking endpoints. `current` is what GET current answers (null is 404);
 * `startStatus` makes starting a search fail with that status. Starting a search answers a new queued ticket.
 * `declineStatus` makes turning down a match fail with that status.
 */
export function buildMatchmakingApi({ current = null as MatchTicket | null, startStatus = 200, leaveStatus = 204, declineStatus = 204 } = {}) {
  const state = { current };
  const fetchImpl = vi.fn(async (input: RequestInfo | URL, init: RequestInit = {}) => {
    const url = new URL(String(input));
    const method = init.method ?? "GET";
    if (url.pathname === "/api/guest/csrf") return buildJsonResponse(200, { token: CSRF_TOKEN });
    if (url.pathname === "/api/matchmaking/tickets/current") {
      if (method === "GET") return state.current ? buildJsonResponse(200, state.current) : buildJsonResponse(404, { title: "No active matchmaking ticket.", status: 404 });
      if (method === "DELETE") {
        if (leaveStatus === 204) state.current = null;
        return leaveStatus === 204 ? new Response(null, { status: 204 }) : buildJsonResponse(leaveStatus, { title: "Leave the matched room instead of the queue.", status: leaveStatus });
      }
    }
    if (method === "POST" && url.pathname === "/api/matchmaking/tickets/current/decline") {
      if (declineStatus !== 204) return buildJsonResponse(declineStatus, { title: "Matchmaking is unavailable.", status: declineStatus });
      state.current = null;
      return new Response(null, { status: 204 });
    }
    if (method === "POST" && (url.pathname === "/api/matchmaking/quick" || url.pathname === "/api/matchmaking/custom")) {
      if (startStatus !== 200) return buildJsonResponse(startStatus, { title: startStatus === 429 ? "Too many requests." : "Matchmaking is unavailable.", status: startStatus });
      const body = JSON.parse(String(init.body)) as { activity: MatchTicket["activity"]; groupSize?: number; language?: MatchTicket["language"] };
      state.current = buildMatchTicket({
        startedSecondsAgo: 0,
        activity: body.activity,
        mode: url.pathname.endsWith("custom") ? "custom" : "quick",
        preferredGroupSize: body.groupSize ?? null,
        language: body.language ?? null,
      });
      return buildJsonResponse(200, state.current);
    }
    return buildJsonResponse(404, { title: "Not found", status: 404 });
  });
  return Object.assign(fetchImpl, { state });
}

/** The requests sent to one matchmaking path, with their method and JSON body. */
export function callsTo(fetchImpl: ReturnType<typeof vi.fn>, path: string) {
  return fetchImpl.mock.calls
    .filter(([input]) => new URL(String(input)).pathname === path)
    .map(([, init]) => ({ method: (init as RequestInit | undefined)?.method ?? "GET", body: (init as RequestInit | undefined)?.body ? JSON.parse(String((init as RequestInit).body)) : undefined, headers: (init as RequestInit | undefined)?.headers }));
}
