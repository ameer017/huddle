import { afterEach, describe, expect, it, vi } from "vitest";
import {
  attestGuestAge,
  createGuestSession,
  endGuestSession,
  fetchGuestSession,
  isGuestApiError,
  parseGuestProfile,
  resetCsrfToken,
  updateGuestProfile,
} from "@/features/guest/guest.api";
import { buildFakeGuestApi, buildGuestProfile, CSRF_TOKEN, GUEST_API } from "@tests/factories/guest.factory";
import { buildJsonResponse, buildNetworkFailure } from "@tests/factories/http.factory";

afterEach(() => {
  resetCsrfToken();
});

describe("fetchGuestSession", () => {
  it("returns the guest, sending the session cookie with the request", async () => {
    const api = buildFakeGuestApi({ guest: buildGuestProfile() });
    await expect(fetchGuestSession(GUEST_API, { fetchImpl: api.fetch })).resolves.toEqual(buildGuestProfile());
    expect(api.calls[0]).toMatchObject({ method: "GET", path: "/api/guest/session", credentials: "include" });
  });

  it("returns null when there is no active session (401), which is not an error", async () => {
    const api = buildFakeGuestApi();
    await expect(fetchGuestSession(GUEST_API, { fetchImpl: api.fetch })).resolves.toBeNull();
  });

  it("calls the API unreachable when the request never gets an answer", async () => {
    const error = await fetchGuestSession(GUEST_API, { fetchImpl: vi.fn(buildNetworkFailure()) }).catch((caught: unknown) => caught);
    expect(isGuestApiError(error, "unreachable")).toBe(true);
  });

  it("gives up after the timeout and calls it unreachable", async () => {
    const hang = vi.fn((_: RequestInfo | URL, init?: RequestInit) => new Promise<Response>((_, reject) => init?.signal?.addEventListener("abort", () => reject(new DOMException("aborted", "AbortError")))));
    const error = await fetchGuestSession(GUEST_API, { fetchImpl: hang, timeoutMs: 5 }).catch((caught: unknown) => caught);
    expect(isGuestApiError(error, "unreachable")).toBe(true);
  });

  it("treats an answer that isn't a guest as a server error", async () => {
    const error = await fetchGuestSession(GUEST_API, { fetchImpl: vi.fn(async () => buildJsonResponse(200, { hello: "world" })) }).catch((caught: unknown) => caught);
    expect(isGuestApiError(error, "server")).toBe(true);
  });
});

describe("writes", () => {
  it("fetch the anti-forgery token once, keep it in memory and send it as a header", async () => {
    const api = buildFakeGuestApi();
    await createGuestSession(GUEST_API, { fetchImpl: api.fetch });
    await attestGuestAge(GUEST_API, { fetchImpl: api.fetch });
    await updateGuestProfile(GUEST_API, { nickname: "Calm Otter", avatarId: "fox" }, { fetchImpl: api.fetch });

    expect(api.calls.map((call) => `${call.method} ${call.path}`)).toEqual([
      "GET /api/guest/csrf",
      "POST /api/guest/create-session",
      "POST /api/guest/attest-age",
      "PATCH /api/guest/update-profile",
    ]);
    expect(api.calls.filter((call) => call.method !== "GET").every((call) => call.csrf === CSRF_TOKEN)).toBe(true);
  });

  it("fetch a fresh token and retry once when the API rejects a stale one", async () => {
    let first = true;
    const api = buildFakeGuestApi();
    const fetchImpl = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      if (String(input).endsWith("/csrf") && first) {
        first = false;
        return buildJsonResponse(200, { token: "stale" });
      }
      return api.fetch(input, init);
    });

    await expect(createGuestSession(GUEST_API, { fetchImpl })).resolves.toMatchObject({ publicId: "gst_test" });
    expect(fetchImpl.mock.calls.filter(([url]) => String(url).endsWith("/csrf"))).toHaveLength(2);
  });

  it("send nickname and avatar as JSON, and report a refused nickname as invalid", async () => {
    const api = buildFakeGuestApi({ guest: buildGuestProfile() });
    await updateGuestProfile(GUEST_API, { nickname: "Swift Puffin", avatarId: "owl" }, { fetchImpl: api.fetch });
    expect(api.calls.at(-1)?.body).toEqual({ nickname: "Swift Puffin", avatarId: "owl" });

    const error = await updateGuestProfile(GUEST_API, { nickname: "Jo", avatarId: "owl" }, { fetchImpl: api.fetch }).catch((caught: unknown) => caught);
    expect(isGuestApiError(error, "invalid")).toBe(true);
  });

  it("report an ended session as unauthorized", async () => {
    const api = buildFakeGuestApi();
    const error = await updateGuestProfile(GUEST_API, { nickname: "Calm Otter", avatarId: "fox" }, { fetchImpl: api.fetch }).catch((caught: unknown) => caught);
    expect(isGuestApiError(error, "unauthorized")).toBe(true);
  });

  it("report a missing age attestation as forbidden", async () => {
    const api = buildFakeGuestApi({ guest: buildGuestProfile({ nickname: null, avatarId: null, ageAttested: false, hasCompletedOnboarding: false }) });
    const error = await updateGuestProfile(GUEST_API, { nickname: "Calm Otter", avatarId: "fox" }, { fetchImpl: api.fetch }).catch((caught: unknown) => caught);
    expect(isGuestApiError(error, "forbidden")).toBe(true);
    expect(api.state.guest).toMatchObject({ ageAttested: false, hasCompletedOnboarding: false, nickname: null });
  });

  it("count ending a session that's already gone as done", async () => {
    const api = buildFakeGuestApi();
    await expect(endGuestSession(GUEST_API, { fetchImpl: api.fetch })).resolves.toBeUndefined();
  });
});

describe("parseGuestProfile", () => {
  it("accepts a guest before onboarding, with no name or avatar yet", () => {
    const fresh = { publicId: "gst_1", nickname: null, avatarId: null, ageAttested: false, hasCompletedOnboarding: false };
    expect(parseGuestProfile(fresh)).toEqual(fresh);
  });

  it("rejects anything missing a field", () => {
    expect(parseGuestProfile({ publicId: "gst_1", nickname: "A" })).toBeNull();
    expect(parseGuestProfile(null)).toBeNull();
  });
});
