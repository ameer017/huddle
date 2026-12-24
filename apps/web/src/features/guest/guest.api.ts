/** A guest as the API describes it. Nickname and avatar stay null until onboarding is done. */
export type GuestProfile = {
  publicId: string;
  nickname: string | null;
  avatarId: string | null;
  ageAttested: boolean;
  hasCompletedOnboarding: boolean;
};

export type GuestProfileUpdate = { nickname: string; avatarId: string };

/**
 * Why a guest request failed.
 * - unauthorized: the session is missing, expired or ended (HTTP 401)
 * - invalid: the API refused what we sent (HTTP 400), e.g. a nickname it doesn't accept
 * - forbidden: the session is active but age has not been attested (HTTP 403)
 * - unreachable: no answer at all (network down, API not running, or timed out)
 * - server: any other answer
 */
export type GuestErrorKind = "unauthorized" | "invalid" | "forbidden" | "unreachable" | "server";

export class GuestApiError extends Error {
  readonly kind: GuestErrorKind;
  readonly status?: number;

  constructor(kind: GuestErrorKind, status?: number) {
    super(`Guest request failed: ${kind}${status ? ` (HTTP ${status})` : ""}`);
    this.name = "GuestApiError";
    this.kind = kind;
    this.status = status;
  }
}

export function isGuestApiError(error: unknown, kind?: GuestErrorKind): error is GuestApiError {
  return error instanceof GuestApiError && (kind === undefined || error.kind === kind);
}

export const GUEST_TIMEOUT_MS = 10_000;
const CSRF_HEADER = "X-CSRF-Token";

export type ApiOptions = { fetchImpl?: typeof fetch; timeoutMs?: number; signal?: AbortSignal };
type Options = ApiOptions;

export function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

const optionalString = (value: unknown): value is string | null => value === null || typeof value === "string";

export function parseGuestProfile(body: unknown): GuestProfile | null {
  if (
    !isRecord(body) ||
    typeof body.publicId !== "string" ||
    !optionalString(body.nickname) ||
    !optionalString(body.avatarId) ||
    typeof body.ageAttested !== "boolean" ||
    typeof body.hasCompletedOnboarding !== "boolean"
  ) {
    return null;
  }
  return {
    publicId: body.publicId,
    nickname: body.nickname,
    avatarId: body.avatarId,
    ageAttested: body.ageAttested,
    hasCompletedOnboarding: body.hasCompletedOnboarding,
  };
}

export async function readJson(response: Response): Promise<unknown> {
  try {
    return await response.json();
  } catch {
    return undefined;
  }
}

/**
 * One request to the guest API. The session itself lives in an HttpOnly cookie the browser sends
 * (credentials: "include"); the web app never sees or stores it.
 */
export async function send(url: string, init: RequestInit, { fetchImpl = fetch, timeoutMs = GUEST_TIMEOUT_MS, signal }: Options): Promise<Response> {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), timeoutMs);
  const forwardAbort = () => controller.abort();
  signal?.addEventListener("abort", forwardAbort, { once: true });
  try {
    return await fetchImpl(url, {
      ...init,
      headers: { Accept: "application/json", ...init.headers },
      credentials: "include",
      cache: "no-store",
      signal: controller.signal,
    });
  } catch (error) {
    if (signal?.aborted) throw error;
    throw new GuestApiError("unreachable");
  } finally {
    clearTimeout(timer);
    signal?.removeEventListener("abort", forwardAbort);
  }
}

function failure(status: number): GuestApiError {
  if (status === 401) return new GuestApiError("unauthorized", status);
  if (status === 400) return new GuestApiError("invalid", status);
  if (status === 403) return new GuestApiError("forbidden", status);
  return new GuestApiError("server", status);
}

/**
 * The anti-forgery token, kept in memory only (never localStorage or sessionStorage).
 * The API also sets it as a cookie; every POST or PATCH must echo it in a header.
 */
let csrfToken: Promise<string> | null = null;

/** Forget the token, e.g. after the API refused it. Also used between tests. */
export function resetCsrfToken(): void {
  csrfToken = null;
}

export async function fetchCsrfToken(baseUrl: string, options: Options = {}): Promise<string> {
  const response = await send(`${baseUrl}/api/guest/csrf`, { method: "GET" }, options);
  const body = await readJson(response);
  if (!response.ok) throw failure(response.status);
  if (!isRecord(body) || typeof body.token !== "string" || body.token === "") throw new GuestApiError("server", response.status);
  return body.token;
}

export function getCsrfToken(baseUrl: string, options: Options = {}): Promise<string> {
  if (!csrfToken) {
    csrfToken = fetchCsrfToken(baseUrl, options);
    csrfToken.catch(() => resetCsrfToken());
  }
  return csrfToken;
}

/** The API's own Problem Details title for a missing or wrong anti-forgery token. */
function isCsrfRejection(status: number, body: unknown): boolean {
  return status === 400 && isRecord(body) && typeof body.title === "string" && /csrf/i.test(body.title);
}

/** POST or PATCH with the anti-forgery header. A stale token is fetched again once, then the request is retried. */
export async function sendProtected(baseUrl: string, path: string, init: RequestInit, options: Options): Promise<{ response: Response; body: unknown }> {
  for (let attempt = 0; ; attempt++) {
    const token = await getCsrfToken(baseUrl, options);
    const response = await send(`${baseUrl}${path}`, { ...init, headers: { ...init.headers, [CSRF_HEADER]: token } }, options);
    const body = response.status === 204 ? undefined : await readJson(response);
    if (attempt === 0 && isCsrfRejection(response.status, body)) {
      resetCsrfToken();
      continue;
    }
    return { response, body };
  }
}

function profileFrom(response: Response, body: unknown): GuestProfile {
  if (!response.ok) throw failure(response.status);
  const profile = parseGuestProfile(body);
  if (!profile) throw new GuestApiError("server", response.status);
  return profile;
}

/** The guest on this device, or null when there is none (no cookie, expired, or ended). */
export async function fetchGuestSession(baseUrl: string, options: Options = {}): Promise<GuestProfile | null> {
  const response = await send(`${baseUrl}/api/guest/session`, { method: "GET" }, options);
  if (response.status === 401) return null;
  return profileFrom(response, await readJson(response));
}

/** Starts a guest session, or renews the one this device already has. */
export async function createGuestSession(baseUrl: string, options: Options = {}): Promise<GuestProfile> {
  const { response, body } = await sendProtected(baseUrl, "/api/guest/create-session", { method: "POST" }, options);
  return profileFrom(response, body);
}

/** Records that the guest confirmed they are 18 or older. */
export async function attestGuestAge(baseUrl: string, options: Options = {}): Promise<GuestProfile> {
  const { response, body } = await sendProtected(baseUrl, "/api/guest/attest-age", { method: "POST" }, options);
  return profileFrom(response, body);
}

/** Saves the nickname and avatar. The first save completes onboarding. */
export async function updateGuestProfile(baseUrl: string, update: GuestProfileUpdate, options: Options = {}): Promise<GuestProfile> {
  const { response, body } = await sendProtected(
    baseUrl,
    "/api/guest/update-profile",
    { method: "PATCH", headers: { "Content-Type": "application/json" }, body: JSON.stringify(update) },
    options,
  );
  return profileFrom(response, body);
}

/** Ends the session on the server and clears its cookie. Ending one that is already gone counts as done. */
export async function endGuestSession(baseUrl: string, options: Options = {}): Promise<void> {
  const { response } = await sendProtected(baseUrl, "/api/guest/logout", { method: "POST" }, options);
  if (response.ok || response.status === 401) return;
  throw failure(response.status);
}
