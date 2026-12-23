import { queryOptions } from "@tanstack/react-query";
import { fetchHealth } from "./health.fetch";

/** Cache keys for health data. Keeping them in one place means refetching or clearing never misses one. */
export const healthKeys = {
  all: ["health"] as const,
  status: (apiBaseUrl: string) => [...healthKeys.all, "status", apiBaseUrl] as const,
};

/**
 * The API's health. fetchHealth never throws for an API problem: "down" and "error" come back as data,
 * so the panel can show them. It only throws when TanStack Query cancels the request.
 */
export function healthQueryOptions(apiBaseUrl: string) {
  return queryOptions({
    queryKey: healthKeys.status(apiBaseUrl),
    queryFn: ({ signal }) => fetchHealth(apiBaseUrl, { signal }),
    // Health should be live: check again on every focus, and don't wait for a retry to show a problem.
    staleTime: 0,
    retry: false,
  });
}
