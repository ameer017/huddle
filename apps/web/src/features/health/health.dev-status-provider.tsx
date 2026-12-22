"use client";

import { createContext, useContext, useMemo, type ReactNode } from "react";
import { apiBaseUrl, environmentLabel } from "@/lib/lib.config";
import { HEALTH_TIMEOUT_MS } from "./health.fetch";
import { deriveHealthView, type HealthView } from "./health.view";
import { useApiHealth } from "./health.use-api";

type DevStatus = {
  view: HealthView;
  checking: boolean;
  checkedAt: Date | null;
  refresh: () => void;
};

const DevStatusContext = createContext<DevStatus | null>(null);

/** One health check shared by the mobile chip and the desktop sidebar chip. */
export function DevStatusProvider({ children }: { children: ReactNode }) {
  const { result, checking, checkedAt, refresh } = useApiHealth(apiBaseUrl);
  const value = useMemo<DevStatus>(
    () => ({
      view: deriveHealthView(result, { apiBaseUrl, environment: environmentLabel, timeoutSeconds: HEALTH_TIMEOUT_MS / 1000 }),
      checking,
      checkedAt,
      refresh,
    }),
    [result, checking, checkedAt, refresh],
  );
  return <DevStatusContext.Provider value={value}>{children}</DevStatusContext.Provider>;
}

export function useDevStatus(): DevStatus | null {
  return useContext(DevStatusContext);
}
