import { queryOptions } from "@tanstack/react-query";
import { fetchActivity, fetchTriviaCategories, isActivityApiError, type ActivitySnapshot } from "./activities.api";

export const activityKeys = {
  all: ["activities"] as const,
  room: (baseUrl: string, publicId: string) => [...activityKeys.all, "room", baseUrl, publicId] as const,
  triviaCategories: (baseUrl: string) => [...activityKeys.all, "trivia-categories", baseUrl] as const,
};

/** How often to look for a game while none has started (a new game can't reach us live until we've joined one). */
export const NO_GAME_POLL_MS = 4_000;
/** How often to check while the live connection is down. */
export const OFFLINE_POLL_MS = 5_000;

/**
 * A room's game. Live updates arrive over the activity connection and are written into this same cache;
 * this query is the first read, the read after a reconnect, and the fallback when the connection is down.
 */
export function roomActivityQueryOptions(baseUrl: string, publicId: string, { live }: { live: boolean }) {
  return queryOptions({
    queryKey: activityKeys.room(baseUrl, publicId),
    queryFn: ({ signal }) => fetchActivity(baseUrl, publicId, { signal }),
    staleTime: 0,
    refetchOnWindowFocus: true,
    refetchInterval: (query) => {
      const data: ActivitySnapshot | null | undefined = query.state.data;
      if (data === null) return NO_GAME_POLL_MS;
      return live ? false : OFFLINE_POLL_MS;
    },
    retry: (failureCount, error) => failureCount < 2 && (isActivityApiError(error, "unreachable") || isActivityApiError(error, "server")),
  });
}

/** Trivia categories rarely change: kept for the visit. */
export function triviaCategoriesQueryOptions(baseUrl: string) {
  return queryOptions({
    queryKey: activityKeys.triviaCategories(baseUrl),
    queryFn: ({ signal }) => fetchTriviaCategories(baseUrl, { signal }),
    staleTime: Infinity,
    retry: 1,
  });
}
