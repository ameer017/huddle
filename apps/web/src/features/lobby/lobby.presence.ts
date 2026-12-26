"use client";

import { queryOptions, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect } from "react";
import { isGuestApiError, isRecord, readJson, send, sendProtected, type ApiOptions } from "@/features/guest/guest.api";
import { apiBaseUrl } from "@/lib/lib.config";

export type OnlineGuest = { publicId: string; nickname: string; avatarId: string };

export const PRESENCE_HEARTBEAT_MS = 15_000;
export const PRESENCE_POLL_MS = 8_000;

export const presenceKeys = {
  all: ["presence"] as const,
  online: (baseUrl: string) => [...presenceKeys.all, "online", baseUrl] as const,
};

function isOnlineGuest(value: unknown): value is OnlineGuest {
  return isRecord(value) && typeof value.publicId === "string" && typeof value.nickname === "string" && typeof value.avatarId === "string";
}

export function parseOnlineGuests(body: unknown): OnlineGuest[] | null {
  if (!Array.isArray(body) || !body.every(isOnlineGuest)) return null;
  return body.map((guest) => ({ publicId: guest.publicId, nickname: guest.nickname, avatarId: guest.avatarId }));
}

export async function fetchOnlineGuests(baseUrl: string, options: ApiOptions = {}): Promise<OnlineGuest[]> {
  try {
    const response = await send(`${baseUrl}/api/presence`, { method: "GET" }, options);
    if (!response.ok) throw new Error("presence");
    const guests = parseOnlineGuests(await readJson(response));
    if (!guests) throw new Error("presence");
    return guests;
  } catch (error) {
    if (isGuestApiError(error)) throw error;
    throw error;
  }
}

export async function heartbeatPresence(baseUrl: string, options: ApiOptions = {}): Promise<void> {
  const { response } = await sendProtected(baseUrl, "/api/presence/heartbeat", { method: "POST" }, options);
  if (!response.ok) throw new Error("presence");
}

export function onlineGuestsQueryOptions(baseUrl: string) {
  return queryOptions({
    queryKey: presenceKeys.online(baseUrl),
    queryFn: ({ signal }) => fetchOnlineGuests(baseUrl, { signal }),
    staleTime: 0,
    refetchInterval: PRESENCE_POLL_MS,
    retry: 1,
  });
}

/** Keeps this guest marked online while the app is open. */
export function useLobbyHeartbeat(baseUrl: string = apiBaseUrl) {
  const queryClient = useQueryClient();
  useEffect(() => {
    let active = true;
    const beat = () => {
      if (!active) return;
      void heartbeatPresence(baseUrl)
        .then(() => {
          if (active) void queryClient.invalidateQueries({ queryKey: presenceKeys.online(baseUrl) });
        })
        .catch(() => undefined);
    };
    beat();
    const id = setInterval(beat, PRESENCE_HEARTBEAT_MS);
    return () => {
      active = false;
      clearInterval(id);
    };
  }, [baseUrl, queryClient]);
}

export function useOnlineGuests(baseUrl: string = apiBaseUrl) {
  return useQuery(onlineGuestsQueryOptions(baseUrl));
}
