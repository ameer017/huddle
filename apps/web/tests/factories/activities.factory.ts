import { vi } from "vitest";
import { CSRF_TOKEN } from "@tests/factories/guest.factory";
import { buildJsonResponse } from "@tests/factories/http.factory";
import type { RoomSnapshot } from "@/features/rooms/rooms.api";
import { buildRoomSnapshot, buildRoomsApiFactory } from "@tests/factories/rooms.factory";

/** A player as the API sends them. "gst_test" is the signed-in test guest. */
export function buildActivityPlayerJson(overrides: Record<string, unknown> = {}) {
  return { publicId: "gst_test", nickname: "Calm Otter", avatarId: "fox", score: 0, submitted: false, ...overrides };
}

export const OWL = buildActivityPlayerJson({ publicId: "gst_owl", nickname: "Night Owl", avatarId: "owl" });
export const BEAR = buildActivityPlayerJson({ publicId: "gst_bear", nickname: "Sunny Bear", avatarId: "bear" });
export const CAT = buildActivityPlayerJson({ publicId: "gst_cat", nickname: "Quiet Cat", avatarId: "cat" });

const publicStates = {
  "would-you-rather": { prompt: "Would you rather…", optionA: "fly", optionB: "be invisible", submittedCount: 0, playerCount: 2, votesA: null, votesB: null, votes: null },
  trivia: { prompt: "What is the largest planet?", options: ["Mars", "Jupiter", "Venus", "Earth"], submittedCount: 0, playerCount: 2, correctIndex: null, answers: null, leaderboard: [] },
  impostor: { category: "Food", submittedCount: 0, playerCount: 4, clues: null, votes: null, impostorPublicId: null, word: null, outcome: null },
} as const;

const firstPhase = { "would-you-rather": "voting", trivia: "answering", impostor: "roles" } as const;

/**
 * A game as GET /api/rooms/{id}/activity sends it (camelCase JSON, before parsing).
 * Defaults to round 1 of an in-progress game, with the signed-in guest and Night Owl playing.
 */
export function buildActivitySnapshotJson({
  activity = "would-you-rather" as keyof typeof publicStates,
  publicState = {} as Record<string, unknown>,
  privateState = {} as Record<string, unknown> | null,
  ...overrides
}: Record<string, unknown> & { activity?: keyof typeof publicStates; publicState?: Record<string, unknown>; privateState?: Record<string, unknown> | null } = {}) {
  return {
    roomPublicId: "room_late",
    activity,
    status: "in_progress",
    currentRound: 1,
    phase: firstPhase[activity],
    endsAt: new Date(Date.now() + 15_000).toISOString(),
    players: activity === "impostor" ? [buildActivityPlayerJson(), OWL, BEAR, CAT] : [buildActivityPlayerJson(), OWL],
    publicState: { ...publicStates[activity], ...publicState },
    privateState,
    ...overrides,
  };
}

/**
 * The room endpoints plus the game ones. `activity` is what GET returns (null: no game yet);
 * start and actions answer with `afterAction`, or echo the current game. `actionError` refuses actions with that title.
 */
export function buildActivityApi({
  activity = buildActivitySnapshotJson() as Record<string, unknown> | null,
  afterAction = null as Record<string, unknown> | null,
  actionError = null as { status: number; title: string } | null,
  categories = [{ id: 9, name: "General Knowledge" }],
} = {}) {
  const rooms = buildRoomsApiFactory();
  let current = activity;
  return vi.fn(async (input: RequestInfo | URL, init: RequestInit = {}) => {
    const url = new URL(String(input));
    const method = init.method ?? "GET";
    const headers = new Headers(init.headers);
    if (url.pathname === "/api/trivia/categories") return buildJsonResponse(200, categories);
    if (/\/activity(\/start|\/actions)?$/.test(url.pathname)) {
      if (method === "GET") return current ? buildJsonResponse(200, current) : buildJsonResponse(404, { title: "Activity was not found.", status: 404 });
      if (headers.get("X-CSRF-Token") !== CSRF_TOKEN) return buildJsonResponse(403, { title: "CSRF token is invalid.", status: 403 });
      if (actionError) return buildJsonResponse(actionError.status, { title: actionError.title, status: actionError.status });
      current = afterAction ?? current;
      return buildJsonResponse(200, current);
    }
    return rooms(input, init);
  });
}

/** The room snapshot for a room of a given type, with the test guest as host or not. */
export function buildGameRoomSnapshot({ type = "public" as "public" | "private" | "matched", host = false } = {}): RoomSnapshot {
  const base = buildRoomSnapshot();
  return {
    ...base,
    room: { ...base.room, type },
    participants: base.participants.map((person) => (person.publicId === "gst_test" ? { ...person, role: host ? ("host" as const) : ("member" as const) } : { ...person, role: host ? ("member" as const) : person.role })),
  };
}
