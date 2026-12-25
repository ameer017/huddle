import { queryOptions } from "@tanstack/react-query";
import { fetchGuestSession, isGuestApiError } from "./guest.api";

export const guestKeys = {
  all: ["guest"] as const,
  session: (baseUrl: string) => [...guestKeys.all, "session", baseUrl] as const,
};

/**
 * The guest on this device. null means there is no active session, which is an answer, not an error.
 * Refetching when the tab comes back into focus is how an expired session gets noticed.
 */
export function guestSessionQueryOptions(baseUrl: string) {
  return queryOptions({
    queryKey: guestKeys.session(baseUrl),
    queryFn: ({ signal }) => fetchGuestSession(baseUrl, { signal }),
    staleTime: 60_000,
    // Reloading on a slow link should keep trying before the guest is treated as gone.
    retry: (failureCount, error) => failureCount < 2 && isGuestApiError(error, "unreachable"),
  });
}
