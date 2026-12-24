import { afterEach, describe, expect, it, vi } from "vitest";
import { resetCsrfToken } from "@/features/guest/guest.api";
import { createRoom, joinInvitation, leaveRoom, listMyRooms, listPublicRooms, reissueInvitation, RoomApiError } from "@/features/rooms/rooms.api";
import { hubErrorKind, isStaleTokenError } from "@/features/rooms/rooms.hub";
import { CSRF_TOKEN, GUEST_API } from "@tests/factories/guest.factory";
import { buildJsonResponse, buildNetworkFailure } from "@tests/factories/http.factory";
import { buildRoomSummary } from "@tests/factories/rooms.factory";

afterEach(() => resetCsrfToken());

/** A fetch that hands out the CSRF token, then answers every other request with `answer`. */
function fetchAnswering(answer: (url: URL, init: RequestInit) => Response) {
  return vi.fn(async (input: RequestInfo | URL, init: RequestInit = {}) => {
    const url = new URL(String(input));
    if (url.pathname === "/api/guest/csrf") return buildJsonResponse(200, { token: CSRF_TOKEN });
    return answer(url, init);
  });
}

describe("listPublicRooms", () => {
  it("returns the rooms the API sends", async () => {
    const room = buildRoomSummary();
    const fetchImpl = fetchAnswering(() => buildJsonResponse(200, [room]));
    await expect(listPublicRooms(GUEST_API, { fetchImpl })).resolves.toEqual([room]);
  });

  it("treats a body that isn't a room list as a server error", async () => {
    const fetchImpl = fetchAnswering(() => buildJsonResponse(200, [{ title: "no id" }]));
    await expect(listPublicRooms(GUEST_API, { fetchImpl })).rejects.toMatchObject({ kind: "server" });
  });

  it("says unreachable when the API doesn't answer", async () => {
    await expect(listPublicRooms(GUEST_API, { fetchImpl: buildNetworkFailure() })).rejects.toMatchObject({ kind: "unreachable" });
  });
});

describe("listMyRooms", () => {
  it("asks for the rooms this guest already belongs to", async () => {
    const room = buildRoomSummary({ type: "private" });
    const fetchImpl = fetchAnswering((url) => {
      expect(url.pathname).toBe("/api/rooms/mine");
      return buildJsonResponse(200, [room]);
    });
    await expect(listMyRooms(GUEST_API, { fetchImpl })).resolves.toEqual([room]);
  });
});

describe("reissueInvitation", () => {
  it("posts to the room's invitations endpoint and keeps the new token", async () => {
    const fetchImpl = fetchAnswering(() => buildJsonResponse(200, { ...buildRoomSummary({ type: "private" }), invitationToken: "tok_new" }));
    const room = await reissueInvitation(GUEST_API, "room_late", { fetchImpl });
    expect(room.invitationToken).toBe("tok_new");
    const [input, init] = fetchImpl.mock.calls.at(-1)!;
    expect(String(input)).toBe(`${GUEST_API}/api/rooms/room_late/invitations`);
    expect(init?.method).toBe("POST");
    expect(new Headers(init?.headers).get("X-CSRF-Token")).toBe(CSRF_TOKEN);
  });
});

describe("createRoom", () => {
  it("sends the anti-forgery header and keeps a private room's one-time invite", async () => {
    const fetchImpl = fetchAnswering(() => buildJsonResponse(201, { ...buildRoomSummary({ type: "private" }), invitationToken: "tok_secret" }));
    const room = await createRoom(GUEST_API, { title: "Puzzles", type: "private", capacity: 8 }, { fetchImpl });
    expect(room.invitationToken).toBe("tok_secret");
    const [, init] = fetchImpl.mock.calls.at(-1)!;
    expect(new Headers(init?.headers).get("X-CSRF-Token")).toBe(CSRF_TOKEN);
    expect(JSON.parse(String(init?.body))).toEqual({ title: "Puzzles", type: "private", capacity: 8 });
  });

  it("reports too many rooms as rate limited", async () => {
    const fetchImpl = fetchAnswering(() => buildJsonResponse(429, { title: "Too many requests.", status: 429 }));
    await expect(createRoom(GUEST_API, { title: "x", type: "public", capacity: 12 }, { fetchImpl })).rejects.toMatchObject({ kind: "rateLimited" });
  });
});

describe("joinInvitation", () => {
  it("sends the invite in the body, never in the address", async () => {
    const fetchImpl = fetchAnswering(() => buildJsonResponse(200, buildRoomSummary({ type: "private" })));
    await joinInvitation(GUEST_API, "tok_secret", { fetchImpl });
    const [input, init] = fetchImpl.mock.calls.at(-1)!;
    expect(String(input)).toBe(`${GUEST_API}/api/invitations/join`);
    expect(String(input)).not.toContain("tok_secret");
    expect(JSON.parse(String(init?.body))).toEqual({ token: "tok_secret" });
  });

  it.each([
    [404, "Room was not found.", "notFound"],
    [409, "Room is full.", "full"],
    [409, "Room is not available.", "unavailable"],
    [403, "Room access is denied.", "forbidden"],
    [401, "Guest session is not active.", "unauthorized"],
  ] as const)("maps HTTP %i %s to %s", async (status, title, kind) => {
    const fetchImpl = fetchAnswering(() => buildJsonResponse(status, { title, status }));
    const error = await joinInvitation(GUEST_API, "tok", { fetchImpl }).catch((caught: unknown) => caught);
    expect(error).toBeInstanceOf(RoomApiError);
    expect(error).toMatchObject({ kind });
  });
});

describe("leaveRoom", () => {
  it("counts leaving a room that's already gone as done", async () => {
    const fetchImpl = fetchAnswering(() => buildJsonResponse(404, { title: "Room was not found.", status: 404 }));
    await expect(leaveRoom(GUEST_API, "room_gone", { fetchImpl })).resolves.toBeUndefined();
  });
});

describe("hubErrorKind", () => {
  it.each([
    ["An unexpected error occurred invoking 'JoinRoom' on the server. HubException: Room was not found.", "notFound"],
    ["HubException: Room is not available.", "unavailable"],
    ["HubException: Guest session is not active.", "unauthorized"],
    ["HubException: Too many requests.", "rateLimited"],
    ["HubException: Message must be 1 to 500 characters.", "invalid"],
    ["HubException: Message contains invalid characters.", "invalid"],
    ["Message channel closed unexpectedly", "server"],
    ["Request body was too large", "server"],
    ["Something else", "server"],
  ] as const)("reads %s as %s", (message, kind) => {
    expect(hubErrorKind(new Error(message))).toBe(kind);
  });
});

describe("isStaleTokenError", () => {
  it("spots a handshake turned away for its anti-forgery token", () => {
    expect(isStaleTokenError(new Error("Failed to complete negotiation with the server: Error: Bad Request: Status code '400'"))).toBe(true);
    expect(isStaleTokenError(new Error("CSRF token is missing or invalid."))).toBe(true);
    expect(isStaleTokenError(new Error("Failed to fetch"))).toBe(false);
  });
});
