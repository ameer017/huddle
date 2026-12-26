"use client";

import { useInternationalization } from "@/internationalization/internationalization.provider";
import { useOnlineGuests } from "./lobby.presence";

/**
 * Live lobby presence as a count in the Discover greeting. The number comes from the API, never a placeholder.
 */
export function PeopleOnline() {
  const { t } = useInternationalization();
  const online = useOnlineGuests();

  if (online.isPending) return null;
  if (online.isError) {
    return <p className="shrink-0 text-sm font-semibold text-muted">{t("lobby.people.errorTitle")}</p>;
  }

  const count = online.data?.length ?? 0;
  return (
    <p className="flex shrink-0 items-center gap-2 text-sm font-semibold text-muted">
      <span aria-hidden="true" className="size-2 rounded-full bg-ok" />
      <span>{t("lobby.people.count", { count })}</span>
    </p>
  );
}
