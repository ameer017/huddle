import type { createFormatter } from "@/internationalization/internationalization.translate";

type Format = ReturnType<typeof createFormatter>;

/** "18 hr" or "40 min" until the room closes, written the reader's way. Never less than 1 minute. */
export function timeLeft(expiresAt: string, format: Format, now: Date = new Date()): string {
  const minutes = Math.max(1, Math.round((Date.parse(expiresAt) - now.getTime()) / 60_000));
  if (minutes < 60) return format.number(minutes, { style: "unit", unit: "minute", unitDisplay: "short" });
  return format.number(Math.round(minutes / 60), { style: "unit", unit: "hour", unitDisplay: "short" });
}

/** The time a message was sent, as hours and minutes. */
export function messageTime(createdAt: string, locale: string): string {
  return new Intl.DateTimeFormat(locale, { hour: "2-digit", minute: "2-digit" }).format(new Date(createdAt));
}
