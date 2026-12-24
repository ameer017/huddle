import { describe, expect, it } from "vitest";
import { inviteLink, nextWithInvite, pendingInvite, withInvite } from "@/features/rooms/rooms.invites";

describe("invites through onboarding", () => {
  it("reads the invite waiting in the address", () => {
    expect(pendingInvite("?invite=tok_secret")).toBe("tok_secret");
    expect(pendingInvite("?other=1")).toBeNull();
    expect(pendingInvite("?invite=")).toBeNull();
  });

  it("keeps the invite on onboarding screens and opens it once the guest is ready", () => {
    expect(nextWithInvite("/welcome", "?invite=tok_secret")).toBe("/welcome?invite=tok_secret");
    expect(nextWithInvite("/", "?invite=tok_secret")).toBe("/?invite=tok_secret");
    expect(nextWithInvite("/lobby?joined=1", "?invite=tok_secret")).toBe("/join/tok_secret");
  });

  it("leaves other addresses alone when there's no invite", () => {
    expect(nextWithInvite("/lobby?joined=1", "")).toBe("/lobby?joined=1");
    expect(withInvite("/welcome", null)).toBe("/welcome");
  });

  it("builds the share link from the token", () => {
    expect(inviteLink("tok secret", "https://huddle.test")).toBe("https://huddle.test/join/tok%20secret");
  });
});
