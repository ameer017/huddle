"use client";

import { useInternationalization } from "@/internationalization/internationalization.provider";
import type { MessageKey } from "@/internationalization/internationalization.translate";
import { cx } from "@/lib/lib.cx";
import type { ThemePreference } from "./theme.preference";
import { useTheme } from "./theme.use";

const options: ReadonlyArray<{ value: ThemePreference; label: MessageKey }> = [
  { value: "system", label: "theme.system" },
  { value: "light", label: "theme.light" },
  { value: "dark", label: "theme.dark" },
];

export function ThemePreferenceControl({ labelledBy }: { labelledBy: string }) {
  const { preference, setPreference } = useTheme();
  const { t } = useInternationalization();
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
            {t(option.label)}
          </button>
        );
      })}
    </div>
  );
}
