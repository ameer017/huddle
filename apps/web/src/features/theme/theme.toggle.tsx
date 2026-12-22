"use client";

import { Icon } from "@/components/ui/ui.icon";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import { useTheme } from "./theme.use";

export function ThemeToggle({ bordered = false }: { bordered?: boolean }) {
  const { resolved, setPreference } = useTheme();
  const { t } = useInternationalization();
  const next = resolved === "dark" ? "light" : "dark";
  return (
    <button
      type="button"
      onClick={() => setPreference(next)}
      aria-label={next === "dark" ? t("theme.switchToDark") : t("theme.switchToLight")}
      className={cx(
        "grid size-11 place-items-center rounded-[var(--radius-control)] text-muted transition-colors hover:bg-elevated hover:text-fg",
        bordered && "border border-line bg-surface",
      )}
    >
      <Icon name={resolved === "dark" ? "sun" : "moon"} size={bordered ? 20 : 22} strokeWidth={1.8} />
    </button>
  );
}
