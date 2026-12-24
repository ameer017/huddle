"use client";

import { useRouter } from "next/navigation";
import { useEffect, useId, useRef, useState, useTransition } from "react";
import { Icon } from "@/components/ui/ui.icon";
import { cx } from "@/lib/lib.cx";
import {
  LOCALE_COOKIE,
  LOCALE_COOKIE_MAX_AGE,
  localeInfo,
  locales,
  type Locale,
} from "./internationalization.config";
import { useInternationalization } from "./internationalization.provider";

function saveLocale(locale: Locale): void {
  // Secure on HTTPS, so the cookie never travels over plain HTTP. Local development runs on http://localhost.
  const secure = window.location.protocol === "https:" ? "; secure" : "";
  document.cookie = `${LOCALE_COOKIE}=${locale}; path=/; max-age=${LOCALE_COOKIE_MAX_AGE}; samesite=lax${secure}`;
  document.documentElement.lang = locale;
  document.documentElement.dir = localeInfo[locale].dir;
}

/** Language menu. Closed it shows the current language; open it lists the others, then closes after a choice. */
export function LanguageMenu({
  placement = "down",
  compact = false,
}: {
  placement?: "down" | "up";
  compact?: boolean;
}) {
  const { locale: current, t } = useInternationalization();
  const router = useRouter();
  const [pending, startTransition] = useTransition();
  const [open, setOpen] = useState(false);
  const root = useRef<HTMLDivElement>(null);
  const listId = useId();
  const names = new Intl.DisplayNames([current], { type: "language" });

  useEffect(() => {
    if (!open) return;
    const onPointer = (event: PointerEvent) => {
      if (!root.current?.contains(event.target as Node)) setOpen(false);
    };
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") setOpen(false);
    };
    document.addEventListener("pointerdown", onPointer);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("pointerdown", onPointer);
      document.removeEventListener("keydown", onKey);
    };
  }, [open]);

  const choose = (locale: Locale) => {
    setOpen(false);
    if (locale === current) return;
    saveLocale(locale);
    // Re-renders server components with the new language; client state such as the theme is kept.
    startTransition(() => router.refresh());
  };

  return (
    <div
      ref={root}
      className={cx("relative min-w-0", compact ? "shrink-0" : "flex-1")}
    >
      <button
        type="button"
        aria-haspopup="listbox"
        aria-expanded={open}
        aria-controls={open ? listId : undefined}
        aria-label={t("profile.language")}
        aria-busy={pending || undefined}
        onClick={() => setOpen((value) => !value)}
        className={cx(
          "flex h-11 items-center justify-between gap-2 rounded-control text-start text-sm font-extrabold text-fg transition-colors hover:bg-surface",
          compact ? "px-2" : "w-full px-3",
        )}
      >
        <span className="truncate" lang={current} dir={localeInfo[current].dir}>
          {localeInfo[current].label}
        </span>
        <Icon
          name="chevronUp"
          size={16}
          strokeWidth={2.2}
          className={cx(
            "shrink-0 text-muted transition-transform",
            open ? "" : "rotate-180",
          )}
        />
      </button>
      {open ? (
        <ul
          id={listId}
          role="listbox"
          aria-label={t("profile.language")}
          className={cx(
            "absolute z-40 flex min-w-52 flex-col gap-0.5 rounded-card border border-line bg-surface p-1 shadow-pop",
            compact ? "inset-e-0" : "inset-x-0",
            placement === "up" ? "bottom-full mb-1" : "top-full mt-1",
          )}
        >
          {locales.map((locale) => {
            const on = locale === current;
            const native = localeInfo[locale].label;
            const shown = names.of(locale);
            const translated =
              shown &&
              shown.localeCompare(native, current, { sensitivity: "base" }) !==
                0
                ? shown
                : undefined;
            const descriptionId = translated
              ? `${listId}-${locale}`
              : undefined;
            return (
              <li key={locale}>
                <button
                  type="button"
                  role="option"
                  aria-selected={on}
                  aria-label={native}
                  aria-describedby={descriptionId}
                  lang={locale}
                  onClick={() => choose(locale)}
                  className={cx(
                    "flex min-h-11 w-full items-center justify-between gap-3 rounded-xl px-3 text-start text-sm",
                    on
                      ? "bg-elevated font-extrabold text-fg"
                      : "font-bold text-muted hover:bg-elevated hover:text-fg",
                  )}
                >
                  <span dir={localeInfo[locale].dir}>{native}</span>
                  {translated ? (
                    <span
                      id={descriptionId}
                      className="text-[13px] font-semibold text-muted"
                      lang={current}
                    >
                      {translated}
                    </span>
                  ) : null}
                </button>
              </li>
            );
          })}
        </ul>
      ) : null}
    </div>
  );
}
