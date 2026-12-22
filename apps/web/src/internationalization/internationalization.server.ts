import { cookies, headers } from "next/headers";
import { cache } from "react";
import { LOCALE_COOKIE, defaultLocale, isLocale, localeInfo, negotiateLocale, type Locale } from "./internationalization.config";
import { allMessages } from "./internationalization.messages";
import { createTranslator } from "./internationalization.translate";

/** The guest's saved choice, otherwise the best match for their browser's languages. Once per request. */
export const getLocale = cache(async (): Promise<Locale> => {
  const saved = (await cookies()).get(LOCALE_COOKIE)?.value;
  if (isLocale(saved)) return saved;
  return negotiateLocale((await headers()).get("accept-language"));
});

/** For server components and metadata: the active language, its direction, its messages and t(). */
export async function getInternationalization() {
  const locale = await getLocale();
  const messages = allMessages[locale];
  return {
    locale,
    dir: localeInfo[locale].dir,
    messages,
    t: createTranslator(messages, { locale, fallback: locale === defaultLocale ? undefined : allMessages[defaultLocale] }),
  };
}
