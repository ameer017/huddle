import { beforeEach, describe, expect, it, vi } from "vitest";

const request = vi.hoisted(() => ({ cookie: undefined as string | undefined, acceptLanguage: null as string | null }));

vi.mock("next/headers", () => ({
  cookies: async () => ({ get: (name: string) => (name === "huddle-locale" && request.cookie !== undefined ? { name, value: request.cookie } : undefined) }),
  headers: async () => new Headers(request.acceptLanguage === null ? {} : { "accept-language": request.acceptLanguage }),
}));

// getLocale is wrapped in React's cache() to run once per request; load a fresh copy for each test.
async function getLocale() {
  vi.resetModules();
  return (await import("@/internationalization/internationalization.server")).getLocale();
}

beforeEach(() => {
  request.cookie = undefined;
  request.acceptLanguage = null;
});

describe("getLocale", () => {
  it("uses a valid huddle-locale cookie over the browser's languages", async () => {
    request.cookie = "ar";
    request.acceptLanguage = "fr-FR,fr;q=0.9";
    expect(await getLocale()).toBe("ar");
  });

  it("ignores an unknown cookie and falls back to Accept-Language", async () => {
    request.cookie = "de";
    request.acceptLanguage = "es-MX,es;q=0.9,en;q=0.5";
    expect(await getLocale()).toBe("es");
  });

  it("uses Accept-Language when there is no cookie", async () => {
    request.acceptLanguage = "pt-BR";
    expect(await getLocale()).toBe("pt");
  });

  it("falls back to English when there is no cookie and no Accept-Language header", async () => {
    expect(await getLocale()).toBe("en");
  });

  it("gives server components translated text for the chosen language", async () => {
    request.cookie = "fr";
    vi.resetModules();
    const { getInternationalization } = await import("@/internationalization/internationalization.server");
    const { locale, dir, t } = await getInternationalization();
    expect({ locale, dir }).toEqual({ locale: "fr", dir: "ltr" });
    expect(t("notFound.title")).toBe("Rien ici");
  });
});
