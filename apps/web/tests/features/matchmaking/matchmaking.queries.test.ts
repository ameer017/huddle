import { describe, expect, it } from "vitest";
import { settleTicket } from "@/features/matchmaking/matchmaking.queries";
import { requestFrom } from "@/features/matchmaking/matchmaking.use-match";
import { buildMatchedTicket, buildMatchTicket } from "@tests/factories/matchmaking.factory";

describe("settleTicket", () => {
  it("uses whatever the API says when there's a search", () => {
    const ticket = buildMatchedTicket();
    expect(settleTicket(buildMatchTicket(), ticket, Date.now())).toBe(ticket);
  });

  it("calls a vanished search expired once its 2 minutes are up", () => {
    const queued = buildMatchTicket({ startedSecondsAgo: 121 });
    expect(settleTicket(queued, null, Date.now())?.status).toBe("expired");
  });

  it("calls it expired only from its real expiry time, not a moment before", () => {
    const queued = buildMatchTicket();
    const expiresAt = Date.parse(queued.expiresAt);
    expect(settleTicket(queued, null, expiresAt - 1_000)?.status).toBe("cancelled");
    expect(settleTicket(queued, null, expiresAt)?.status).toBe("expired");
  });

  it("calls it dropped when it vanished early, like after a lost connection", () => {
    expect(settleTicket(buildMatchTicket({ startedSecondsAgo: 30 }), null, Date.now())?.status).toBe("cancelled");
  });

  it("keeps an ended search on screen, and forgets one that was matched", () => {
    const expired = buildMatchTicket({ status: "expired" });
    expect(settleTicket(expired, null, Date.now())).toBe(expired);
    expect(settleTicket(buildMatchedTicket(), null, Date.now())).toBeNull();
    expect(settleTicket(undefined, null, Date.now())).toBeNull();
  });
});

describe("requestFrom", () => {
  it("repeats the same kind of search", () => {
    expect(requestFrom(buildMatchTicket({ activity: "impostor" }))).toEqual({ mode: "quick", activity: "impostor" });
    expect(requestFrom(buildMatchTicket({ mode: "custom", preferredGroupSize: 6, language: "pt" }))).toEqual({ mode: "custom", activity: "trivia", groupSize: 6, language: "pt" });
  });
});
