import { describe, expect, it } from "vitest";
import { locales, localeInfo, negotiateLocale } from "@/internationalization/internationalization.config";
import { allMessages } from "@/internationalization/internationalization.messages";
import { createFormatter, createTranslator, interpolate } from "@/internationalization/internationalization.translate";
import { en, type Messages } from "@/internationalization/messages/messages.en";

function flatten(node: unknown, prefix = ""): Record<string, string> {
  if (typeof node === "string") return { [prefix]: node };
  return Object.entries(node as Record<string, unknown>).reduce<Record<string, string>>(
    (out, [key, value]) => ({ ...out, ...flatten(value, prefix ? `${prefix}.${key}` : key) }),
    {},
  );
}

const placeholders = (text: string) => [...text.matchAll(/\{(\w+)\}/g)].map((m) => m[1]).sort();
const english = flatten(en);

describe.each(locales.filter((locale) => locale !== "en"))("%s translation", (locale) => {
  const translated = flatten(allMessages[locale]);

  it("has exactly the same keys as English", () => {
    expect(Object.keys(translated).sort()).toEqual(Object.keys(english).sort());
  });

  it("keeps every {placeholder} from English", () => {
    const mismatched = Object.keys(english).filter(
      (key) => JSON.stringify(placeholders(english[key]!)) !== JSON.stringify(placeholders(translated[key] ?? "")),
    );
    expect(mismatched).toEqual([]);
  });

  it("has no empty strings", () => {
    expect(Object.entries(translated).filter(([, value]) => value.trim() === "")).toEqual([]);
  });
});

describe("negotiateLocale", () => {
  it("picks the first supported language from the browser, by quality", () => {
    expect(negotiateLocale("pt-BR,pt;q=0.9,en;q=0.8")).toBe("pt");
    expect(negotiateLocale("de-DE,de;q=0.9,fr;q=0.8,en;q=0.5")).toBe("fr");
    expect(negotiateLocale("en;q=0.4,ar;q=0.9")).toBe("ar");
    expect(negotiateLocale("ES-mx")).toBe("es");
  });

  it("falls back to English", () => {
    expect(negotiateLocale(null)).toBe("en");
    expect(negotiateLocale("")).toBe("en");
    expect(negotiateLocale("de,ja;q=0.8")).toBe("en");
    expect(negotiateLocale("fr;q=0")).toBe("en");
  });
});

describe("translator", () => {
  it("fills placeholders and leaves unknown ones visible", () => {
    expect(interpolate("Checked at {time}", { time: "10:00" })).toBe("Checked at 10:00");
    expect(interpolate("Error {code}", {})).toBe("Error {code}");
  });

  it("falls back to English when a translation is missing", () => {
    const partial = { ...allMessages.fr, notFound: { ...allMessages.fr.notFound, back: undefined } } as unknown as Messages;
    const t = createTranslator(partial, { locale: "fr", fallback: en });
    expect(t("notFound.back")).toBe("Back to Discover");
    expect(t("notFound.title")).toBe("Rien ici");
  });

  it("writes numbers inside sentences the way each language does", () => {
    expect(createTranslator(en)("health.detail.timeout", { host: "api", seconds: 1500 })).toBe("No answer from api within 1,500s");
    expect(createTranslator(allMessages.fr, { locale: "fr" })("health.detail.timeout", { host: "api", seconds: 1500 })).toBe(
      `Aucune réponse de api en ${new Intl.NumberFormat("fr").format(1500)} s`,
    );
    expect(createTranslator(allMessages.ar, { locale: "ar" })("health.status.error", { code: 503 })).toBe(
      `خطأ ${new Intl.NumberFormat("ar").format(503)}`,
    );
  });

  it("formats dates and numbers for each language", () => {
    const day = new Date(Date.UTC(2026, 11, 22, 12));
    expect(createFormatter("en").date(day)).toBe("Dec 22, 2026");
    expect(createFormatter("fr").date(day)).toBe("22 déc. 2026");
    expect(createFormatter("es").number(1234.5)).toBe(new Intl.NumberFormat("es").format(1234.5));
    expect(createFormatter("pt").number(0.25, { style: "percent" })).toBe("25%");
  });

  it("joins lists in each language", () => {
    expect(createFormatter("en").list(["PostgreSQL", "Redis"])).toBe("PostgreSQL and Redis");
    expect(createFormatter("fr").list(["PostgreSQL", "Redis"])).toBe("PostgreSQL et Redis");
  });

  it("marks Arabic as right to left and the rest as left to right", () => {
    expect(locales.filter((locale) => localeInfo[locale].dir === "rtl")).toEqual(["ar"]);
  });
});
