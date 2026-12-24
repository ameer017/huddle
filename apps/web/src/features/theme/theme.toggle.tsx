"use client";

import { Icon, type IconName } from "@/components/ui/ui.icon";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import type { MessageKey } from "@/internationalization/internationalization.translate";
import { cx } from "@/lib/lib.cx";
import type { ThemePreference } from "./theme.preference";
import { useTheme } from "./theme.use";

const cycle: Record<ThemePreference, ThemePreference> = { system: "light", light: "dark", dark: "system" };
const icon: Record<ThemePreference, IconName> = { system: "monitor", light: "sun", dark: "moon" };
const nextLabel: Record<ThemePreference, MessageKey> = {
  system: "theme.switchToLight",
  light: "theme.switchToDark",
  dark: "theme.switchToSystem",
};

/** One icon for the current appearance. Each click moves system → light → dark, and the page follows. */
export function ThemeToggle({ bordered = false }: { bordered?: boolean }) {
  const { preference, setPreference } = useTheme();
  const { t } = useInternationalization();
  return (
    <button
      type="button"
      onClick={() => setPreference(cycle[preference])}
      aria-label={t(nextLabel[preference])}
      className={cx(
        "grid size-11 shrink-0 place-items-center rounded-var(--radius-control) text-muted transition-colors hover:bg-elevated hover:text-fg",
        bordered && "border border-line bg-surface",
      )}
    >
      <Icon name={icon[preference]} size={bordered ? 20 : 22} strokeWidth={1.8} />
    </button>
  );
}
