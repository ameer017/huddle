"use client";

import { cx } from "@/lib/lib.cx";
import type { ThemePreference } from "./theme.preference";
import { useTheme } from "./theme.use";

const options: ReadonlyArray<{ value: ThemePreference; label: string }> = [
  { value: "system", label: "System" },
  { value: "light", label: "Light" },
  { value: "dark", label: "Dark" },
];

export function ThemePreferenceControl({ labelledBy }: { labelledBy: string }) {
  const { preference, setPreference } = useTheme();
  return (
    <div role="radiogroup" aria-labelledby={labelledBy} className="grid grid-cols-3 gap-1 rounded-2xl bg-elevated p-1">
      {options.map((option) => {
        const on = preference === option.value;
        return (
          <button
            key={option.value}
            type="button"
            role="radio"
            aria-checked={on}
            onClick={() => setPreference(option.value)}
            className={cx(
              "h-11 rounded-xl text-sm font-bold transition-colors",
              on ? "bg-surface text-fg shadow-[0_1px_2px_rgb(0_0_0/0.08)]" : "text-muted hover:text-fg",
            )}
          >
            {option.label}
          </button>
        );
      })}
    </div>
  );
}
