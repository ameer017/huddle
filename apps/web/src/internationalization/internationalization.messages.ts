import type { Locale } from "./internationalization.config";
import { ar } from "./messages/messages.ar";
import { en, type Messages } from "./messages/messages.en";
import { es } from "./messages/messages.es";
import { fr } from "./messages/messages.fr";
import { pt } from "./messages/messages.pt";

/** All languages. Imported on the server only; the browser receives just the active language. */
export const allMessages: Record<Locale, Messages> = { en, fr, pt, es, ar };
