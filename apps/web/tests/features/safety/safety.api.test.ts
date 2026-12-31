import { afterEach, describe, expect, it, vi } from "vitest";
import { resetCsrfToken } from "@/features/guest/guest.api";
import { hubErrorKind } from "@/features/rooms/rooms.hub";
import { readModerationNotice } from "@/features/rooms/rooms.use-live-room";
import { blockGuest, hostMuteGuest, muteGuest, removeGuest, REPORT_DETAILS_MAX, reportGuest } from "@/features/safety/safety.api";
import { hideGuest, removeFromRoom } from "@/features/safety/safety.live-state";
import { CSRF_TOKEN, GUEST_API } from "@tests/factories/guest.factory";
import { buildJsonResponse } from "@tests/factories/http.factory";
import { buildChatMessage, buildLiveRoom } from "@tests/factories/rooms.factory";

afterEach(() => resetCsrfToken());

function fetchAnswering(answer: (url: URL, init: RequestInit) => Response) {
  return vi.fn(async (input: RequestInfo | URL, init: RequestInit = {}) => {
    const url = new URL(String(input));
    if (url.pathname === "/api/guest/csrf") return buildJsonResponse(200, { token: CSRF_TOKEN });
    return answer(url, init);
  });
}

const target = { guestPublicId: "gst_owl", roomPublicId: "room_late" };
const sent = (fetchImpl: ReturnType<typeof fetchAnswering>) => {
  const [input, init] = fetchImpl.mock.calls.at(-1)!;
  return { path: new URL(String(input)).pathname, body: JSON.parse(String(init?.body)), init: init! };
};

describe("safety API", () => {
  it("sends a report with the reason and a trimmed note, with the CSRF token", async () => {
    const fetchImpl = fetchAnswering(() => new Response(null, { status: 204 }));
    await reportGuest(GUEST_API, { ...target, reason: "spam", details: "  keeps posting links  " }, { fetchImpl });
    const call = sent(fetchImpl);
    expect(call.path).toBe("/api/reports");
    expect(call.body).toEqual({ ...target, reason: "spam", details: "keeps posting links" });
    expect(call.init.method).toBe("POST");
  });

  it("sends no note when the box is empty, and cuts a long one to the API's limit", async () => {
    const fetchImpl = fetchAnswering(() => new Response(null, { status: 204 }));
    await reportGuest(GUEST_API, { ...target, reason: "other", details: "   " }, { fetchImpl });
    expect(sent(fetchImpl).body.details).toBeNull();
    await reportGuest(GUEST_API, { ...target, reason: "other", details: "a".repeat(REPORT_DETAILS_MAX + 50) }, { fetchImpl });
    expect(sent(fetchImpl).body.details).toHaveLength(REPORT_DETAILS_MAX);
  });

  it("posts block and mute with who and where", async () => {
    const fetchImpl = fetchAnswering(() => new Response(null, { status: 204 }));
    await blockGuest(GUEST_API, target, { fetchImpl });
    expect(sent(fetchImpl)).toMatchObject({ path: "/api/blocks", body: target });
    await muteGuest(GUEST_API, target, { fetchImpl });
    expect(sent(fetchImpl)).toMatchObject({ path: "/api/mutes", body: target });
  });

  it("posts the host's remove and mute to the room", async () => {
    const fetchImpl = fetchAnswering(() => new Response(null, { status: 204 }));
    await removeGuest(GUEST_API, target, { fetchImpl });
    expect(sent(fetchImpl)).toMatchObject({ path: "/api/rooms/room_late/kick", body: { guestPublicId: "gst_owl" } });
    await hostMuteGuest(GUEST_API, target, { fetchImpl });
    expect(sent(fetchImpl)).toMatchObject({ path: "/api/rooms/room_late/mute", body: { guestPublicId: "gst_owl" } });
  });

  it.each([
    [429, "Too many requests.", "rateLimited"],
    [404, "Participant was not found.", "notFound"],
    [403, "Room access is denied.", "forbidden"],
    [403, "You are muted in this room.", "muted"],
    [403, "You cannot join this room.", "banned"],
  ])("turns %i %s into %s", async (status, title, kind) => {
    const fetchImpl = fetchAnswering(() => buildJsonResponse(status, { title, status }));
    await expect(blockGuest(GUEST_API, target, { fetchImpl })).rejects.toMatchObject({ kind });
  });

  it("reads the hub's muted and banned errors", () => {
    expect(hubErrorKind(new Error("An unexpected error occurred invoking 'SendMessage' on the server. HubException: You are muted in this room."))).toBe("muted");
    expect(hubErrorKind(new Error("HubException: You cannot join this room."))).toBe("banned");
  });

  it("reads moderation notices and ignores anything else", () => {
    expect(readModerationNotice({ action: "kicked", roomPublicId: "room_late" })).toBe("kicked");
    expect(readModerationNotice({ action: "muted" })).toBe("muted");
    expect(readModerationNotice({ action: "promoted" })).toBeNull();
    expect(readModerationNotice("kicked")).toBeNull();
  });
});

describe("hiding and removing people from the live room", () => {
  it("hides someone everywhere after a block or mute, keeping their seat", () => {
    const room = buildLiveRoom({ messages: [buildChatMessage(), buildChatMessage({ senderPublicId: "gst_test", body: "Mine" })] });
    const hidden = hideGuest(room, "gst_owl");
    expect(hidden.participants.map((person) => person.publicId)).toEqual(["gst_test"]);
    expect(hidden.presence.map((person) => person.publicId)).toEqual(["gst_test"]);
    expect(hidden.messages.map((message) => message.body)).toEqual(["Mine"]);
    expect(hidden.room.occupancy).toBe(room.room.occupancy);
  });

  it("frees the seat of someone the host removed, but keeps what they said", () => {
    const room = buildLiveRoom();
    const after = removeFromRoom(room, "gst_owl");
    expect(after.participants.map((person) => person.publicId)).toEqual(["gst_test"]);
    expect(after.room.occupancy).toBe(room.room.occupancy - 1);
    expect(after.messages).toHaveLength(room.messages.length);
  });
});
