import { joinPath } from "./rooms.paths";

/**
 * Invite links. A private room's invite is kept in this tab's memory only (never in localStorage,
 * sessionStorage or a cookie). The API returns it when the room is made and when the host reissues
 * one; a refresh loses whatever this tab was holding.
 */
const invites = new Map<string, string>();

/**
 * Someone who opens an invite before they have a guest takes it through onboarding in the address
 * (/?invite=… then /welcome?invite=…), so a refresh on the way doesn't lose it. It's the same link
 * they opened, so nothing new is exposed, and it never goes into browser storage.
 */
export const INVITE_PARAM = "invite";

export function rememberInvite(publicId: string, token: string): void {
  invites.set(publicId, token);
}

export function inviteToken(publicId: string): string | null {
  return invites.get(publicId) ?? null;
}

export function inviteLink(token: string, origin: string = typeof window === "undefined" ? "" : window.location.origin): string {
  return `${origin}${joinPath(token)}`;
}

/** The invite waiting in the current address, if any. */
export function pendingInvite(search: string = typeof window === "undefined" ? "" : window.location.search): string | null {
  const token = new URLSearchParams(search).get(INVITE_PARAM);
  return token && token.trim() !== "" ? token : null;
}

/** An onboarding address that carries the invite along. */
export function withInvite(path: string, token: string | null): string {
  if (!token) return path;
  const [base, query = ""] = path.split("?");
  const params = new URLSearchParams(query);
  params.set(INVITE_PARAM, token);
  return `${base}?${params.toString()}`;
}

/**
 * Where an onboarding step goes next, keeping a waiting invite:
 * onboarding screens ("/" and "/welcome") keep it in the address, and once the guest is ready it opens the invite instead.
 */
export function nextWithInvite(target: string, search?: string): string {
  const token = pendingInvite(search);
  if (!token) return target;
  const base = target.split("?")[0];
  if (base === "/" || base === "/welcome") return withInvite(base, token);
  return joinPath(token);
}

/** For tests. */
export function resetInvites(): void {
  invites.clear();
}
