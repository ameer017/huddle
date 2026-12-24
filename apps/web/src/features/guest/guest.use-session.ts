"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useCallback } from "react";
import { apiBaseUrl } from "@/lib/lib.config";
import {
  attestGuestAge,
  createGuestSession,
  endGuestSession,
  isGuestApiError,
  updateGuestProfile,
  type GuestProfile,
  type GuestProfileUpdate,
} from "./guest.api";
import { guestKeys, guestSessionQueryOptions } from "./guest.queries";

/** The guest on this device: data is the profile, null when there is none, undefined while loading. */
export function useGuestSession(baseUrl: string = apiBaseUrl) {
  return useQuery(guestSessionQueryOptions(baseUrl));
}

/** Puts a new answer about the session into the cache, so every screen showing the guest updates at once. */
function useSetSession(baseUrl: string) {
  const queryClient = useQueryClient();
  return useCallback((profile: GuestProfile | null) => queryClient.setQueryData(guestKeys.session(baseUrl), profile), [queryClient, baseUrl]);
}

/**
 * Remembers, in memory only, that the guest ended their own session, so the app goes back to the
 * entry screen instead of saying the session expired.
 */
let endedByGuest = false;

export function wasEndedByGuest(): boolean {
  return endedByGuest;
}

/** "I'm 18+, let's go": starts (or renews) the session, then records the age confirmation. */
export function useStartGuest(baseUrl: string = apiBaseUrl) {
  const setSession = useSetSession(baseUrl);
  return useMutation({
    mutationFn: async () => {
      await createGuestSession(baseUrl);
      return attestGuestAge(baseUrl);
    },
    onSuccess: (profile) => {
      endedByGuest = false;
      setSession(profile);
    },
  });
}

/**
 * Saves nickname and avatar.
 * A 401 means the session ended meanwhile, so the cache is told there is none.
 * A 403 means age was never attested, so the session is fetched again and the route can send the guest back to entry.
 */
export function useSaveGuestProfile(baseUrl: string = apiBaseUrl) {
  const queryClient = useQueryClient();
  const setSession = useSetSession(baseUrl);
  return useMutation({
    mutationFn: (update: GuestProfileUpdate) => updateGuestProfile(baseUrl, update),
    onSuccess: setSession,
    onError: (error) => {
      if (isGuestApiError(error, "unauthorized")) setSession(null);
      if (isGuestApiError(error, "forbidden")) {
        void queryClient.invalidateQueries({ queryKey: guestKeys.session(baseUrl) });
      }
    },
  });
}

/** "End session": the server forgets the guest and clears the cookie, then the app returns to the entry screen. */
export function useEndGuestSession(baseUrl: string = apiBaseUrl) {
  const setSession = useSetSession(baseUrl);
  return useMutation({
    mutationFn: () => endGuestSession(baseUrl),
    onSuccess: () => {
      endedByGuest = true;
      setSession(null);
    },
  });
}
