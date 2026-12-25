import { describe, expect, it } from "vitest";
import { addMessage, addPendingMessage, applyPresence, applyTyping, buildFeed, dropPendingMessage } from "@/features/rooms/rooms.live-state";
import { buildChatMessage, buildLiveRoom, buildPresenceGuest } from "@tests/factories/rooms.factory";

describe("live room state", () => {
  it("adds a message once, even when it arrives twice", () => {
    const message = buildChatMessage({ body: "Second", createdAt: "2026-12-24T20:06:00Z" });
    const once = addMessage(buildLiveRoom(), message);
    expect(addMessage(once, message).messages).toHaveLength(2);
  });

  it("replaces a pending bubble with the server's copy of the same message", () => {
    const pending = buildChatMessage({ senderPublicId: "gst_test", nickname: "Calm Otter", avatarId: "fox", body: "Hi all", createdAt: "2026-12-24T20:10:00Z", pendingId: "pending-1" });
    const confirmed = buildChatMessage({ senderPublicId: "gst_test", nickname: "Calm Otter", avatarId: "fox", body: "Hi all", createdAt: "2026-12-24T20:10:01Z" });
    const shown = addPendingMessage(buildLiveRoom(), pending);
    expect(shown.messages).toHaveLength(2);
    expect(addMessage(shown, confirmed).messages).toEqual([expect.objectContaining({ body: "Hey!" }), confirmed]);
    expect(dropPendingMessage(shown, "pending-1").messages).toHaveLength(1);
  });

  it("stops showing someone as typing once their message lands", () => {
    const typing = applyTyping(buildLiveRoom(), { ...buildPresenceGuest(), typing: true });
    expect(typing.typing).toHaveLength(1);
    expect(addMessage(typing, buildChatMessage({ body: "Done" })).typing).toHaveLength(0);
  });

  it("gives a newcomer a seat and a notice, and doesn't count someone twice", () => {
    const badger = buildPresenceGuest({ publicId: "gst_badger", nickname: "Lucky Badger", avatarId: "bunny" });
    const joined = applyPresence(buildLiveRoom(), { ...badger, state: "joined" }, new Date("2026-12-24T20:10:00Z"));
    expect(joined.room.occupancy).toBe(3);
    expect(joined.participants.map((person) => person.nickname)).toContain("Lucky Badger");
    expect(joined.notices).toEqual([expect.objectContaining({ kind: "joined", guest: badger })]);
    expect(applyPresence(joined, { ...badger, state: "joined" }).room.occupancy).toBe(3);
  });

  it("keeps the seat but drops presence and typing when someone heads out", () => {
    const owl = buildPresenceGuest();
    const typing = applyTyping(buildLiveRoom(), { ...owl, typing: true });
    const left = applyPresence(typing, { ...owl, state: "left" });
    expect(left.presence.map((person) => person.publicId)).not.toContain(owl.publicId);
    expect(left.typing).toEqual([]);
    expect(left.participants.map((person) => person.publicId)).toContain(owl.publicId);
  });

  it("ignores events it can't read", () => {
    const room = buildLiveRoom();
    expect(applyPresence(room, { nickname: "No id", state: "joined" })).toBe(room);
    expect(applyTyping(room, "nonsense")).toBe(room);
    expect(addMessage(room, { body: 1 })).toBe(room);
  });

  it("puts messages and notices in time order", () => {
    const badger = buildPresenceGuest({ publicId: "gst_badger", nickname: "Lucky Badger" });
    const room = applyPresence(buildLiveRoom(), { ...badger, state: "joined" }, new Date("2026-12-24T20:02:00Z"));
    expect(buildFeed(room).map((item) => item.type)).toEqual(["notice", "message"]);
  });
});
