import { queryOptions, type QueryClient } from "@tanstack/react-query";
import { fetchCurrentTicket, isMatchApiError, type MatchTicket } from "./matchmaking.api";

export const matchKeys = {
  all: ["matchmaking"] as const,
  current: (baseUrl: string) => [...matchKeys.all, "current", baseUrl] as const,
};

/** While queued, ask again this often. It keeps the search alive if the live connection can't open, and catches a missed update. */
export const SEARCH_POLL_MS = 5_000;

/**
 * What to show after a check. The API answers "no search" both when the 2 minutes ran out and when a dropped
 * connection lost the place, so a search that vanishes while queued is kept, marked expired or cancelled by the time.
 * A search that already ended stays on screen until a new one starts.
 */
export function settleTicket(previous: MatchTicket | null | undefined, fetched: MatchTicket | null, now: number): MatchTicket | null {
  if (fetched) return fetched;
  if (!previous || previous.status === "matched") return null;
  if (previous.status !== "queued") return previous;
  // Only once its own expiry time has passed is it "nobody turned up"; before that it was let go (lost connection, another tab).
  return { ...previous, status: now >= Date.parse(previous.expiresAt) ? "expired" : "cancelled" };
}

/** This guest's open search, or how the last one ended. Polled while queued. */
export function currentTicketQueryOptions(baseUrl: string, queryClient: QueryClient) {
  const queryKey = matchKeys.current(baseUrl);
  return queryOptions({
    queryKey,
    queryFn: async ({ signal }) => settleTicket(queryClient.getQueryData<MatchTicket | null>(queryKey), await fetchCurrentTicket(baseUrl, { signal }), Date.now()),
    staleTime: 0,
    refetchInterval: (query) => (query.state.data?.status === "queued" ? SEARCH_POLL_MS : false),
    retry: (failureCount, error) => failureCount < 1 && isMatchApiError(error, "unreachable"),
  });
}
