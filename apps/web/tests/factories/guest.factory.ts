import { vi } from "vitest";
import type { GuestProfile } from "@/features/guest/guest.api";
import { apiBaseUrl } from "@/lib/lib.config";
import { buildJsonResponse } from "./http.factory";

/** The base URL the app uses in tests (no NEXT_PUBLIC_API_BASE_URL set). */
export const GUEST_API = apiBaseUrl;

/** A guest who finished onboarding. Override what the test is about: `buildGuestProfile({ nickname: null })`. */
export function buildGuestProfile(overrides: Partial<GuestProfile> = {}): GuestProfile {
  const profile: GuestProfile = {
    publicId: "gst_test",
    nickname: "Calm Otter",
    avatarId: "fox",
    ageAttested: true,
    hasCompletedOnboarding: true,
    ...overrides,
  };
  return {
    ...profile,
    hasCompletedOnboarding:
      overrides.hasCompletedOnboarding ?? (profile.ageAttested && profile.nickname !== null && profile.avatarId !== null),
  };
}

/** Confirmed 18+, no name or avatar yet: the state "Make your guest" expects. */
export function buildAttestedGuest(overrides: Partial<GuestProfile> = {}): GuestProfile {
  return buildGuestProfile({ nickname: null, avatarId: null, ...overrides });
}

export const CSRF_TOKEN = "csrf-test-token";

type Call = { method: string; path: string; csrf: string | null; body: unknown; credentials: RequestCredentials | undefined };

/**
 * A stand-in for the guest API, used as `fetch`. It keeps one guest in memory and follows the real
 * rules: 401 without a session, CSRF header required on writes, nickname 3 to 20 characters.
 * Set `down: true` to make every request fail like an unreachable server.
 */
export function buildFakeGuestApi({ guest = null as GuestProfile | null, down = false } = {}) {
  const state = { guest, down };
  const calls: Call[] = [];

  const fetch = vi.fn(async (input: RequestInfo | URL, init: RequestInit = {}) => {
    if (state.down) throw new TypeError("Failed to fetch");
    const url = new URL(String(input));
    const method = init.method ?? "GET";
    const headers = new Headers(init.headers);
    const body = typeof init.body === "string" ? JSON.parse(init.body) : undefined;
    calls.push({ method, path: url.pathname, csrf: headers.get("X-CSRF-Token"), body, credentials: init.credentials });

    if (method !== "GET" && headers.get("X-CSRF-Token") !== CSRF_TOKEN) {
      return buildJsonResponse(400, { title: "CSRF token is missing or invalid.", status: 400 });
    }
    const inactive = () => buildJsonResponse(401, { title: "Guest session is not active.", status: 401 });

    switch (`${method} ${url.pathname}`) {
      case "GET /api/guest/csrf":
        return buildJsonResponse(200, { token: CSRF_TOKEN });
      case "GET /api/guest/session":
        return state.guest ? buildJsonResponse(200, state.guest) : inactive();
      case "POST /api/guest/create-session":
        state.guest ??= buildGuestProfile({ nickname: null, avatarId: null, ageAttested: false });
        return buildJsonResponse(200, state.guest);
      case "POST /api/guest/attest-age":
        if (!state.guest) return inactive();
        state.guest = { ...state.guest, ageAttested: true };
        return buildJsonResponse(200, state.guest);
      case "PATCH /api/guest/update-profile": {
        if (!state.guest) return inactive();
        if (!state.guest.ageAttested) {
          return buildJsonResponse(403, { title: "Age attestation is required.", status: 403 });
        }
        const { nickname, avatarId } = body as { nickname: string; avatarId: string };
        const length = nickname.trim().length;
        if (length < 3 || length > 20) return buildJsonResponse(400, { title: "Nickname must be 3 to 20 characters.", status: 400 });
        state.guest = { ...state.guest, nickname: nickname.trim(), avatarId, hasCompletedOnboarding: true };
        return buildJsonResponse(200, state.guest);
      }
      case "POST /api/guest/logout":
        state.guest = null;
        return new Response(null, { status: 204 });
      default:
        return buildJsonResponse(404, { title: "Not Found", status: 404 });
    }
  });

  return { fetch, calls, state };
}
