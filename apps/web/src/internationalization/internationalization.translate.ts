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

/** Replaces {name} placeholders. A missing param is left visible so it gets noticed, never silently dropped. */
export function interpolate(template: string, params?: MessageParams): string {
  if (!params) return template;
  return template.replace(/\{(\w+)\}/g, (match, name: string) => (name in params ? String(params[name]) : match));
}

export function createTranslator(messages: Messages, fallback?: Messages): Translate {
  return (key, params) => interpolate(lookup(messages, key) ?? (fallback && lookup(fallback, key)) ?? key, params);
}

/** Dates, times and lists in the reader's language, using the browser's and Node's built-in Intl. */
export function createFormatter(locale: Locale) {
  const time = new Intl.DateTimeFormat(locale, { hour: "2-digit", minute: "2-digit", second: "2-digit" });
  const list = new Intl.ListFormat(locale, { style: "long", type: "conjunction" });
  return {
    time: (date: Date) => time.format(date),
    list: (items: readonly string[]) => list.format(items),
  };
}

export type Formatter = ReturnType<typeof createFormatter>;
