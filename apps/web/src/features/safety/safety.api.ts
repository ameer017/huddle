import type { ApiOptions } from "@/features/guest/guest.api";
import { postRoomAction } from "@/features/rooms/rooms.api";

/** The reasons the API accepts for a report, in the order the form shows them. */
export const REPORT_REASONS = ["harassment", "hate", "sexual-content", "spam", "impersonation", "other"] as const;
export type ReportReason = (typeof REPORT_REASONS)[number];

/** The API keeps up to this many characters of a report's note. */
export const REPORT_DETAILS_MAX = 1000;

/** Who an action is about, and the room you share with them. */
export type ModerationTarget = { guestPublicId: string; roomPublicId: string };

export type ReportInput = ModerationTarget & { reason: ReportReason; details: string };

/** Reports someone in a room you share. They aren't told who reported them. */
export function reportGuest(baseUrl: string, { guestPublicId, roomPublicId, reason, details }: ReportInput, options: ApiOptions = {}): Promise<void> {
  const note = details.trim().slice(0, REPORT_DETAILS_MAX);
  return postRoomAction(baseUrl, "/api/reports", { guestPublicId, roomPublicId, reason, details: note || null }, options);
}

/** Blocks someone everywhere: neither of you sees the other's messages or presence. There's no unblock yet. */
export function blockGuest(baseUrl: string, target: ModerationTarget, options: ApiOptions = {}): Promise<void> {
  return postRoomAction(baseUrl, "/api/blocks", target, options);
}

/** Hides someone in this room, for you only. There's no unmute yet. */
export function muteGuest(baseUrl: string, target: ModerationTarget, options: ApiOptions = {}): Promise<void> {
  return postRoomAction(baseUrl, "/api/mutes", target, options);
}

/** Host only, not in matched rooms: takes someone out of the room for good. */
export function removeGuest(baseUrl: string, { guestPublicId, roomPublicId }: ModerationTarget, options: ApiOptions = {}): Promise<void> {
  return postRoomAction(baseUrl, `/api/rooms/${encodeURIComponent(roomPublicId)}/kick`, { guestPublicId }, options);
}

/** Host only, not in matched rooms: they can stay and read, but can't send messages in this room. */
export function hostMuteGuest(baseUrl: string, { guestPublicId, roomPublicId }: ModerationTarget, options: ApiOptions = {}): Promise<void> {
  return postRoomAction(baseUrl, `/api/rooms/${encodeURIComponent(roomPublicId)}/mute`, { guestPublicId }, options);
}
