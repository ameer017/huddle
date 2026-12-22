"use client";

import { useRouter } from "next/navigation";
import { useId, useTransition } from "react";
import { cx } from "@/lib/lib.cx";
import { LOCALE_COOKIE, LOCALE_COOKIE_MAX_AGE, localeInfo, locales, type Locale } from "./internationalization.config";
import { useInternationalization } from "./internationalization.provider";

function saveLocale(locale: Locale): void {
  // Secure on HTTPS, so the cookie never travels over plain HTTP. Local development runs on http://localhost.
  const secure = window.location.protocol === "https:" ? "; secure" : "";
  document.cookie = `${LOCALE_COOKIE}=${locale}; path=/; max-age=${LOCALE_COOKIE_MAX_AGE}; samesite=lax${secure}`;
  document.documentElement.lang = locale;
  document.documentElement.dir = localeInfo[locale].dir;
}

/** Language picker for Profile. Each language is listed in its own name, with the current language's name beside it. */
export function LanguageControl({ labelledBy }: { labelledBy: string }) {
  const { locale: current } = useInternationalization();
  const router = useRouter();
  const [pending, startTransition] = useTransition();
  const idPrefix = useId();
  const names = new Intl.DisplayNames([current], { type: "language" });

  const choose = (locale: Locale) => {
    if (locale === current) return;
    saveLocale(locale);
    // Re-renders server components with the new language; client state such as the theme is kept.
    startTransition(() => router.refresh());
  };

  return (
    <div role="radiogroup" aria-labelledby={labelledBy} aria-busy={pending || undefined} className="flex flex-col gap-1 rounded-2xl bg-elevated p-1">
      {locales.map((locale) => {
        const on = locale === current;
        const native = localeInfo[locale].label;
        // The language's name in the current language, unless it is the same word ("Français" / "français").
        const shown = names.of(locale);
        const translated = shown && shown.localeCompare(native, current, { sensitivity: "base" }) !== 0 ? shown : undefined;
        return (
          <button
            key={locale}
            type="button"
            role="radio"
            aria-checked={on}
            // Screen readers read the language's own name, then its name in the current language as a
            // separate description, instead of running both together ("Français français").
            aria-label={native}
            aria-describedby={translated ? `${idPrefix}-${locale}` : undefined}
            lang={locale}
            onClick={() => choose(locale)}
            className={cx(
              "flex min-h-11 items-center justify-between gap-3 rounded-xl px-3.5 text-start text-sm transition-colors",
              on ? "bg-surface font-extrabold text-fg shadow-[0_1px_2px_rgb(0_0_0/0.08)]" : "font-bold text-muted hover:text-fg",
            )}
          >
            <span dir={localeInfo[locale].dir}>{native}</span>
            {translated ? (
              <span className="text-[13px] font-semibold text-muted" lang={current} id={`${idPrefix}-${locale}`}>
                {translated}
              </span>
            ) : null}
          </button>
        );
      })}
    </div>
  );
}
