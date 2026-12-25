import { afterEach, describe, expect, it } from "vitest";
import { resetCsrfToken } from "@/features/guest/guest.api";
import { declineMatch, fetchCurrentTicket, isMatchApiError, leaveQueue, parseMatchTicket, startCustomMatch, startQuickMatch } from "@/features/matchmaking/matchmaking.api";
import { GUEST_API } from "@tests/factories/guest.factory";
import { buildNetworkFailure } from "@tests/factories/http.factory";
import { buildMatchmakingApi, buildMatchTicket, callsTo } from "@tests/factories/matchmaking.factory";

afterEach(() => resetCsrfToken());

describe("parseMatchTicket", () => {
  it("reads a ticket the way the API sends it, and leaves interests out", () => {
    const ticket = parseMatchTicket({ ...buildMatchTicket(), interests: ["music"] });
    expect(ticket).toMatchObject({ status: "queued", mode: "quick", activity: "trivia", preferredGroupSize: null, language: null });
    expect(ticket).not.toHaveProperty("interests");
  });

  it("refuses anything that isn't a ticket", () => {
    expect(parseMatchTicket({ ...buildMatchTicket(), status: "waiting" })).toBeNull();
    expect(parseMatchTicket({ ...buildMatchTicket(), activity: "chess" })).toBeNull();
    expect(parseMatchTicket(null)).toBeNull();
  });

  it("refuses times it can't read, so no timer or duration is ever NaN", () => {
    expect(parseMatchTicket({ ...buildMatchTicket(), expiresAt: "soon" })).toBeNull();
    expect(parseMatchTicket({ ...buildMatchTicket(), expiresAt: "" })).toBeNull();
    expect(parseMatchTicket({ ...buildMatchTicket({ status: "matched" }), matchedAt: "not a date" })).toBeNull();
    expect(parseMatchTicket({ ...buildMatchTicket({ status: "matched" }), matchedAt: new Date().toISOString() })?.matchedAt).not.toBeNull();
  });
});

describe("matchmaking requests", () => {
  it("joins the quick and custom queues with the anti-forgery header", async () => {
    const api = buildMatchmakingApi();
    await startQuickMatch(GUEST_API, "trivia", { fetchImpl: api });
    await startCustomMatch(GUEST_API, { activity: "impostor", groupSize: 6, language: "ar" }, { fetchImpl: api });
    expect(callsTo(api, "/api/matchmaking/quick")[0]).toMatchObject({ method: "POST", body: { activity: "trivia" }, headers: { "X-CSRF-Token": "csrf-test-token" } });
    expect(callsTo(api, "/api/matchmaking/custom")[0]?.body).toEqual({ activity: "impostor", groupSize: 6, language: "ar" });
  });

  it("treats no current search as null, not an error", async () => {
    expect(await fetchCurrentTicket(GUEST_API, { fetchImpl: buildMatchmakingApi() })).toBeNull();
  });

  it("names why a search couldn't start", async () => {
    await expect(startQuickMatch(GUEST_API, "trivia", { fetchImpl: buildMatchmakingApi({ startStatus: 503 }) })).rejects.toSatisfy((error) => isMatchApiError(error, "unavailable"));
    await expect(startQuickMatch(GUEST_API, "trivia", { fetchImpl: buildMatchmakingApi({ startStatus: 429 }) })).rejects.toSatisfy((error) => isMatchApiError(error, "rateLimited"));
    await expect(fetchCurrentTicket(GUEST_API, { fetchImpl: buildNetworkFailure() })).rejects.toSatisfy((error) => isMatchApiError(error, "unreachable"));
  });

  it("leaves the queue, and reports a match that formed first", async () => {
    const api = buildMatchmakingApi({ current: buildMatchTicket() });
    await leaveQueue(GUEST_API, { fetchImpl: api });
    expect(callsTo(api, "/api/matchmaking/tickets/current").map((call) => call.method)).toEqual(["DELETE"]);
    await expect(leaveQueue(GUEST_API, { fetchImpl: buildMatchmakingApi({ leaveStatus: 409 }) })).rejects.toSatisfy((error) => isMatchApiError(error, "conflict"));
  });

  it("declines a match, and counts nothing to decline as done", async () => {
    const api = buildMatchmakingApi();
    await declineMatch(GUEST_API, { fetchImpl: api });
    expect(callsTo(api, "/api/matchmaking/tickets/current/decline")[0]?.method).toBe("POST");
  });
});
