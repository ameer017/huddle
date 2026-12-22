"use client";

import { createContext, useContext, useMemo, type ReactNode } from "react";
import { defaultLocale, localeInfo, type Direction, type Locale } from "./internationalization.config";
import { createFormatter, createTranslator, type Formatter, type Translate } from "./internationalization.translate";
import { en, type Messages } from "./messages/messages.en";

type Internationalization = { locale: Locale; dir: Direction; t: Translate; format: Formatter };

function build(locale: Locale, messages: Messages): Internationalization {
  return {
    locale,
    dir: localeInfo[locale].dir,
    // English fills any gap, so a missing translation shows English rather than a raw key.
    t: createTranslator(messages, { locale, fallback: locale === defaultLocale ? undefined : en }),
    format: createFormatter(locale),
  };
}

/** English by default, so components also render outside the provider (tests, isolated previews). */
const InternationalizationContext = createContext<Internationalization>(build(defaultLocale, en));

export function InternationalizationProvider({ locale, messages, children }: { locale: Locale; messages: Messages; children: ReactNode }) {
  const value = useMemo(() => build(locale, messages), [locale, messages]);
  return <InternationalizationContext.Provider value={value}>{children}</InternationalizationContext.Provider>;
}

/** t() for text, format for dates, times and lists, plus the active language and direction. */
export function useInternationalization(): Internationalization {
  return useContext(InternationalizationContext);
}
