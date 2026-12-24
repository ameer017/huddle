"use client";

import Link from "next/link";
import type { ReactNode } from "react";
import { Button } from "@/components/ui/ui.button";
import { GuestAvatar } from "@/features/guest/guest.avatar";
import type { AvatarId } from "@/features/guest/guest.avatars";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import type { MessageKey } from "@/internationalization/internationalization.translate";
import { cx } from "@/lib/lib.cx";

const linkButton = "inline-flex h-13 items-center justify-center gap-2 rounded-2xl px-6 text-base font-extrabold transition-colors";

/** The arched doorway every join and room state is drawn around, with an avatar standing in it. */
export function Doorway({ avatarId, open = false, children }: { avatarId?: AvatarId; open?: boolean; children?: ReactNode }) {
  return (
    <div aria-hidden="true" className="relative mx-auto grid h-[150px] w-[120px] place-items-end justify-center">
      <span className={cx("absolute inset-x-0 bottom-0 top-0 rounded-t-full border-[3px] border-b-0", open ? "border-accent bg-accent-soft" : "border-line-strong bg-elevated")} />
      {avatarId ? <GuestAvatar avatarId={avatarId} size={72} decorative className="relative mb-3" /> : null}
      {children}
    </div>
  );
}

type RoomMessageProps = {
  avatarId?: AvatarId;
  title: MessageKey;
  description?: MessageKey;
  /** The main button: a retry, say. */
  action?: { label: MessageKey; onClick: () => void; loading?: boolean };
  /** Back to Hangouts, under the main button. */
  browse?: boolean;
  role?: "alert" | "status";
};

/** A full-screen message in the room: closed, full, not found, couldn't connect. */
export function RoomMessage({ avatarId, title, description, action, browse = true, role = "alert" }: RoomMessageProps) {
  const { t } = useInternationalization();
  return (
    <div className="flex flex-1 flex-col items-center justify-center gap-6 px-8 py-12 text-center">
      <Doorway avatarId={avatarId} />
      <div role={role} className="max-w-sm">
        <h1 className="text-[26px] font-extrabold leading-tight tracking-[-0.02em] text-fg">{t(title)}</h1>
        {description ? <p className="mt-2 text-[15px] leading-relaxed text-muted">{t(description)}</p> : null}
      </div>
      <div className="flex w-full max-w-xs flex-col gap-2.5">
        {action ? (
          <Button size="lg" onClick={action.onClick} loading={action.loading}>
            {t(action.label)}
          </Button>
        ) : null}
        {browse ? (
          <Link href="/rooms" className={cx(linkButton, action ? "border border-line bg-elevated text-fg hover:border-line-strong" : "bg-accent-fill text-on-accent hover:bg-accent-fill-hover")}>
            {t("rooms.room.browse")}
          </Link>
        ) : null}
      </div>
    </div>
  );
}

/** "Opening the door…" while the room connects. */
export function OpeningDoor() {
  const { t } = useInternationalization();
  return (
    <div role="status" className="flex flex-1 flex-col items-center justify-center gap-6 px-8 py-12 text-center">
      <Doorway open>
        <span className="relative mb-12 size-8 animate-spin rounded-full border-[3px] border-line-strong border-t-accent motion-reduce:animate-none" />
      </Doorway>
      <p className="text-xl font-extrabold tracking-[-0.015em] text-fg">{t("rooms.room.joining")}</p>
    </div>
  );
}
