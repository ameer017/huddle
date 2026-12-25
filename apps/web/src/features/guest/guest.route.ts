"use client";

import { useRouter } from "next/navigation";
import { useEffect, useRef } from "react";
import type { GuestProfile } from "./guest.api";
import { nextWithInvite } from "@/features/rooms/rooms.invites";
import { useGuestSession, wasEndedByGuest } from "./guest.use-session";

/**
 * What a screen needs before it can show:
 * - entry: anyone; a guest who already finished onboarding goes straight to the lobby
 * - attested: a guest who confirmed they're 18+ but hasn't picked a name and avatar yet
 * - onboarded: a guest who confirmed they're 18+ and has a name and avatar (every page inside the app)
 */
export type GuestNeed = "entry" | "attested" | "onboarded";

export type GuestRouteState =
  | { status: "loading" }
  | { status: "unreachable"; retry: () => void; retrying: boolean }
  | { status: "ready"; guest: GuestProfile | null };

/** Where a guest in this state should be instead, or null to stay. */
export function guestRedirect(need: GuestNeed, guest: GuestProfile | null, hadGuest: boolean, endedByGuest: boolean): string | null {
  if (!guest) {
    if (need === "entry") return null;
    return hadGuest && !endedByGuest ? "/session-ended" : "/";
  }
  if (guest.hasCompletedOnboarding && guest.ageAttested) return need === "onboarded" ? null : "/lobby";
  // A guest who already confirmed 18+ should finish the name-and-avatar step, not start over.
  if (need === "entry") return guest.ageAttested ? "/welcome" : null;
  if (!guest.ageAttested) return "/";
  return need === "attested" ? null : "/welcome";
}

/**
 * Sends the guest to the right screen for their session, and says what to show meanwhile.
 * Nothing about the session is kept in web storage: the answer always comes from the API.
 */
export function useGuestRoute(need: GuestNeed, { hold = false }: { hold?: boolean } = {}): GuestRouteState {
  const router = useRouter();
  const session = useGuestSession();
  const { data, isError, isFetching, refetch } = session;
  // Whether this screen has seen a guest: losing one afterwards means the session ended, not that it never began.
  const hadGuest = useRef(false);

  useEffect(() => {
    // hold: the screen is navigating on its own (e.g. just saved the guest), so don't race it.
    if (data === undefined || hold) return;
    const target = guestRedirect(need, data, hadGuest.current, wasEndedByGuest());
    if (data) hadGuest.current = true;
    // An invite someone opened before onboarding rides along in the address until they can use it.
    if (target) router.replace(target === "/session-ended" ? target : nextWithInvite(target));
  }, [data, need, hold, router]);

  if (data === undefined) {
    if (isError) return { status: "unreachable", retry: () => void refetch(), retrying: isFetching };
    return { status: "loading" };
  }
  // Leaving for another screen: show the loading state rather than flash this one.
  if (!hold && guestRedirect(need, data, false, false)) return { status: "loading" };
  return { status: "ready", guest: data };
}
