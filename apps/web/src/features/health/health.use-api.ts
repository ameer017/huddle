"use client";

import { useQuery } from "@tanstack/react-query";
import { useCallback, useMemo } from "react";
import type { HealthResult } from "./health.fetch";
import { healthQueryOptions } from "./health.queries";

export type ApiHealth = {
  /** null until the first answer (or failure) arrives. */
  result: HealthResult | null;
  checking: boolean;
  checkedAt: Date | null;
  refresh: () => void;
};

/** Asks the API for its health on mount, when the tab regains focus, and on demand. */
export function useApiHealth(apiBaseUrl: string): ApiHealth {
  const { data, isFetching, dataUpdatedAt, refetch } = useQuery(healthQueryOptions(apiBaseUrl));

  // Stable across renders while the data is unchanged, so memoised consumers don't re-render.
  const checkedAt = useMemo(() => (dataUpdatedAt ? new Date(dataUpdatedAt) : null), [dataUpdatedAt]);
  const refresh = useCallback(() => {
    // A newer check replaces one still in flight.
    void refetch({ cancelRefetch: true });
  }, [refetch]);

  return { result: data ?? null, checking: isFetching, checkedAt, refresh };
}
