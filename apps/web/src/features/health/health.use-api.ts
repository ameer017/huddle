"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { fetchHealth, type HealthResult } from "./health.fetch";

export type ApiHealth = {
  /** null until the first answer (or failure) arrives. */
  result: HealthResult | null;
  checking: boolean;
  checkedAt: Date | null;
  refresh: () => void;
};

/** Asks the API for its health on mount, when the tab regains focus, and on demand. */
export function useApiHealth(apiBaseUrl: string): ApiHealth {
  const [result, setResult] = useState<HealthResult | null>(null);
  const [checking, setChecking] = useState(true);
  const [checkedAt, setCheckedAt] = useState<Date | null>(null);
  const inFlight = useRef<AbortController | null>(null);

  const refresh = useCallback(() => {
    inFlight.current?.abort();
    const controller = new AbortController();
    inFlight.current = controller;
    setChecking(true);
    fetchHealth(apiBaseUrl, { signal: controller.signal })
      .then((next) => {
        if (controller.signal.aborted) return;
        setResult(next);
        setCheckedAt(new Date());
        setChecking(false);
      })
      .catch(() => {
        // Aborted because a newer check started or the component unmounted.
      });
  }, [apiBaseUrl]);

  useEffect(() => {
    // Defer the first check so it runs after paint, not during the effect itself.
    const first = setTimeout(refresh, 0);
    const onVisible = () => {
      if (document.visibilityState === "visible") refresh();
    };
    window.addEventListener("focus", refresh);
    document.addEventListener("visibilitychange", onVisible);
    return () => {
      clearTimeout(first);
      window.removeEventListener("focus", refresh);
      document.removeEventListener("visibilitychange", onVisible);
      inFlight.current?.abort();
    };
  }, [refresh]);

  return { result, checking, checkedAt, refresh };
}
