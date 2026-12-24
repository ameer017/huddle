"use client";

import Link from "next/link";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { GuestAvatar } from "./guest.avatar";
import { useGuestSession } from "./guest.use-session";

/** The guest's face in the phone header, a shortcut to Profile. Nothing shows until there is a guest. */
export function GuestHeaderAvatar() {
  const { data: guest } = useGuestSession();
  const { t } = useInternationalization();
  if (!guest?.nickname) return null;
  return (
    <Link href="/settings" aria-label={t("guest.header.profile", { name: guest.nickname })} className="grid size-11 place-items-center rounded-full">
      <GuestAvatar avatarId={guest.avatarId} nickname={guest.nickname} size={34} decorative />
    </Link>
  );
}

/** Desktop sidebar: who you are, above the developer status. */
export function GuestSidebarCard() {
  const { data: guest } = useGuestSession();
  const { t } = useInternationalization();
  if (!guest?.nickname) return null;
  return (
    <Link href="/settings" className="flex items-center gap-3 rounded-[var(--radius-control)] px-2.5 py-2 transition-colors hover:bg-surface">
      <GuestAvatar avatarId={guest.avatarId} nickname={guest.nickname} size={36} decorative />
      <span className="min-w-0">
        <span className="block truncate text-[15px] font-extrabold text-fg">{guest.nickname}</span>
        <span className="block text-xs font-semibold text-muted">{t("guest.profile.onDevice")}</span>
      </span>
    </Link>
  );
}
