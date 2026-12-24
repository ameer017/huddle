"use client";

import Image from "next/image";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import { avatarLabel, avatarSrc, isAvatarId } from "./guest.avatars";

type GuestAvatarProps = {
  /** The avatarId the API stores. An id this app doesn't know falls back to the nickname's first letter. */
  avatarId: string | null | undefined;
  nickname?: string | null;
  size: number;
  /** Decorative when the name is written next to it, so screen readers don't hear it twice. */
  decorative?: boolean;
  className?: string;
};

export function GuestAvatar({ avatarId, nickname, size, decorative = false, className }: GuestAvatarProps) {
  const { t } = useInternationalization();
  const frame = cx("relative inline-block shrink-0 rounded-full", className);
  const ring = <span aria-hidden="true" className="pointer-events-none absolute inset-0 rounded-full shadow-[inset_0_0_0_1px_rgb(39_55_71/0.12)]" />;

  if (isAvatarId(avatarId)) {
    return (
      <span className={frame} style={{ width: size, height: size }}>
        <Image src={avatarSrc(avatarId)} alt={decorative ? "" : avatarLabel(avatarId, t)} width={size} height={size} unoptimized className="block rounded-full" />
        {ring}
      </span>
    );
  }

  const initial = nickname?.trim().charAt(0).toUpperCase() ?? "";
  return (
    <span
      className={cx(frame, "grid place-items-center bg-elevated font-extrabold text-muted")}
      style={{ width: size, height: size, fontSize: Math.round(size * 0.42) }}
      aria-hidden={decorative || undefined}
      role={decorative ? undefined : "img"}
      aria-label={decorative ? undefined : (nickname ?? undefined)}
    >
      {initial}
      {ring}
    </span>
  );
}
