/**
 * Languages the app ships in. English is the source language; the others were agreed in issue #35.
 * Translation covers the app's own text, not content inside activities (trivia questions and so on).
 */
export const locales = ["en", "fr", "pt", "es", "ar"] as const;
export type Locale = (typeof locales)[number];

export const defaultLocale: Locale = "en";

/** Cookie, not localStorage: the server needs the choice to render the right language on the first paint. */
export const LOCALE_COOKIE = "huddle-locale";
export const LOCALE_COOKIE_MAX_AGE = 60 * 60 * 24 * 365;

export type Direction = "ltr" | "rtl";

/** `label` is each language's own name, so people can find theirs whatever the current language is. */
export const localeInfo: Record<Locale, { label: string; dir: Direction }> = {
  en: { label: "English", dir: "ltr" },
  fr: { label: "Français", dir: "ltr" },
  pt: { label: "Português", dir: "ltr" },
  es: { label: "Español", dir: "ltr" },
  ar: { label: "العربية", dir: "rtl" },
};

export function isLocale(value: unknown): value is Locale {
  return typeof value === "string" && (locales as readonly string[]).includes(value);
}

/**
 * Picks the best supported language from an Accept-Language header, e.g. "pt-BR,pt;q=0.9,en;q=0.8".
 * Matches on the primary subtag only (pt-BR and pt-PT both get Portuguese).
 */
export function negotiateLocale(acceptLanguage: string | null | undefined): Locale {
  if (!acceptLanguage) return defaultLocale;
  const ranked = acceptLanguage
    .split(",")
    .map((part, index) => {
      const [tag = "", ...params] = part.trim().split(";");
      const q = params.map((p) => p.trim()).find((p) => p.startsWith("q="));
      const quality = q ? Number.parseFloat(q.slice(2)) : 1;
      return { primary: tag.toLowerCase().split("-")[0] ?? "", quality: Number.isFinite(quality) ? quality : 0, index };
    })
    .filter((entry) => entry.quality > 0)
    .sort((a, b) => b.quality - a.quality || a.index - b.index);
  return ranked.map((entry) => entry.primary).find(isLocale) ?? defaultLocale;
}
