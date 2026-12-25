import type { Translate } from "@/internationalization/internationalization.translate";
import { isMatchApiError } from "./matchmaking.api";

/** One short line for a search that couldn't start, shown next to the button that started it. */
export function searchErrorText(error: unknown, t: Translate): string {
  return isMatchApiError(error, "rateLimited") ? t("lobby.quickMatch.rateLimited") : t("lobby.quickMatch.unavailable");
}
