"use client";

import { useCallback, useSyncExternalStore } from "react";
import {
  THEME_CHANGE_EVENT,
  readPreference,
  resolveTheme,
  savePreference,
  type ResolvedTheme,
  type ThemePreference,
} from "./theme.preference";

function subscribe(onChange: () => void): () => void {
  const media = window.matchMedia("(prefers-color-scheme: dark)");
  const onSystemChange = () => {
    if (readPreference() === "system") {
      document.documentElement.dataset.theme = resolveTheme("system");
    }
    onChange();
  };
  window.addEventListener(THEME_CHANGE_EVENT, onChange);
  window.addEventListener("storage", onChange);
  media.addEventListener("change", onSystemChange);
  return () => {
    window.removeEventListener(THEME_CHANGE_EVENT, onChange);
    window.removeEventListener("storage", onChange);
    media.removeEventListener("change", onSystemChange);
  };
}

function snapshot(): string {
  const preference = readPreference();
  return `${preference}:${resolveTheme(preference)}`;
}

/** Server render has no theme; "system:light" keeps markup stable until hydration. */
function serverSnapshot(): string {
  return "system:light";
}

export function useTheme(): {
  preference: ThemePreference;
  resolved: ResolvedTheme;
  setPreference: (preference: ThemePreference) => void;
} {
  const value = useSyncExternalStore(subscribe, snapshot, serverSnapshot);
  const [preference, resolved] = value.split(":") as [ThemePreference, ResolvedTheme];
  const setPreference = useCallback((next: ThemePreference) => savePreference(next), []);
  return { preference, resolved, setPreference };
}
