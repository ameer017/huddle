import type { Locale } from "./internationalization.config";
import type { Messages } from "./messages/messages.en";

/** Every translatable string, as a dot path: "lobby.quickMatch.title". */
export type MessageKey = Leaves<Messages>;

type Leaves<T, Prefix extends string = ""> = {
  [K in keyof T & string]: T[K] extends string ? `${Prefix}${K}` : Leaves<T[K], `${Prefix}${K}.`>;
}[keyof T & string];

export type MessageParams = Record<string, string | number>;
export type Translate = (key: MessageKey, params?: MessageParams) => string;

function lookup(messages: Messages, key: string): string | undefined {
  let node: unknown = messages;
  for (const part of key.split(".")) {
    if (typeof node !== "object" || node === null) return undefined;
    node = (node as Record<string, unknown>)[part];
  }
  return typeof node === "string" ? node : undefined;
}

/**
 * Replaces {name} placeholders. Numbers are written the way the reader's language writes them.
 * A missing param is left visible so it gets noticed, never silently dropped.
 */
export function interpolate(template: string, params?: MessageParams, formatNumber: (value: number) => string = String): string {
  if (!params) return template;
  return template.replace(/\{(\w+)\}/g, (match, name: string) => {
    if (!(name in params)) return match;
    const value = params[name];
    return typeof value === "number" ? formatNumber(value) : String(value);
  });
}

/**
 * t() for one language. Missing keys fall back to the fallback messages (English), then to the key itself.
 * Counts in copy will need Intl.PluralRules: Arabic has six plural forms, so a one/many pair is not enough.
 */
export function createTranslator(messages: Messages, { fallback, locale = "en" }: { fallback?: Messages; locale?: Locale } = {}): Translate {
  const number = new Intl.NumberFormat(locale);
  return (key, params) => interpolate(lookup(messages, key) ?? (fallback && lookup(fallback, key)) ?? key, params, (value) => number.format(value));
}

/** Dates, times, numbers and lists in the reader's language, using the browser's and Node's built-in Intl. */
export function createFormatter(locale: Locale) {
  const time = new Intl.DateTimeFormat(locale, { hour: "2-digit", minute: "2-digit", second: "2-digit" });
  const date = new Intl.DateTimeFormat(locale, { dateStyle: "medium" });
  const number = new Intl.NumberFormat(locale);
  const list = new Intl.ListFormat(locale, { style: "long", type: "conjunction" });
  return {
    time: (value: Date) => time.format(value),
    date: (value: Date) => date.format(value),
    number: (value: number, options?: Intl.NumberFormatOptions) => (options ? new Intl.NumberFormat(locale, options).format(value) : number.format(value)),
    list: (items: readonly string[]) => list.format(items),
  };
}

export type Formatter = ReturnType<typeof createFormatter>;
