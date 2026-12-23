import { QueryClient, isServer } from "@tanstack/react-query";

/**
 * Defaults for data that comes from the API. A feature can override any of these in its own
 * queryOptions (see health.queries.ts).
 */
export function makeQueryClient(): QueryClient {
  return new QueryClient({
    defaultOptions: {
      queries: {
        // Treat data as fresh for 30s, so moving between pages doesn't refetch everything.
        staleTime: 30_000,
        // Check again when the tab comes back into view.
        refetchOnWindowFocus: true,
        // One quiet retry for a flaky connection; the UI shows the error after that.
        retry: 1,
      },
    },
  });
}

let browserClient: QueryClient | undefined;

/**
 * The server makes a new client per request, so one visitor's data never reaches another.
 * The browser keeps one client for the whole visit, so the cache survives page changes.
 */
export function getQueryClient(): QueryClient {
  if (isServer) return makeQueryClient();
  browserClient ??= makeQueryClient();
  return browserClient;
}
