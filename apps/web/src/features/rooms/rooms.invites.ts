/**
 * Invite links, kept in this tab's memory only: never in localStorage, sessionStorage or a cookie.
 * The API returns a private room's invite once, when the room is made, so a refresh loses it.
 */
const invites = new Map<string, string>();

/** An invite link someone opened before they had a guest. Used once onboarding is done. */
let pendingInvite: string | null = null;

export function rememberInvite(publicId: string, token: string): void {
  invites.set(publicId, token);
}

export function inviteToken(publicId: string): string | null {
  return invites.get(publicId) ?? null;
}

export function inviteLink(token: string, origin: string = typeof window === "undefined" ? "" : window.location.origin): string {
  return `${origin}/join/${encodeURIComponent(token)}`;
}

export function holdPendingInvite(token: string): void {
  pendingInvite = token;
}

/** Where to go after onboarding: the invite someone opened earlier, or the fallback. Reading it clears it. */
export function takePendingInvitePath(fallback: string): string {
  const token = pendingInvite;
  pendingInvite = null;
  return token ? `/join/${encodeURIComponent(token)}` : fallback;
}

/** For tests. */
export function resetInvites(): void {
  invites.clear();
  pendingInvite = null;
}
