"use client";

import { useId, useState } from "react";
import { Badge } from "@/components/ui/ui.badge";
import { Button } from "@/components/ui/ui.button";
import { Icon } from "@/components/ui/ui.icon";
import { Sheet } from "@/components/ui/ui.sheet";
import { StatusDot } from "@/components/ui/ui.status-dot";
import { GuestAvatar } from "@/features/guest/guest.avatar";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import type { RoomParticipant } from "./rooms.api";
import type { LiveRoom } from "./rooms.live-state";
import { DoorTile } from "./rooms.door";
import { InviteTicket, PublicRoomTicket } from "./rooms.invite-ticket";
import { inviteToken } from "./rooms.invites";
import { SeatDots } from "./rooms.seats";
import { timeLeft } from "./rooms.time";
import { useCloseRoom, useReissueInvitation } from "./rooms.use-rooms";

/**
 * Who's in the room: everyone with a seat, connected people first with a green dot ("Here"),
 * members who stepped away after them ("Away").
 * With `onPick`, everyone else is a button that opens mute, block and report.
 */
export function PeopleList({ room, myId, onPick }: { room: LiveRoom; myId: string | undefined; onPick?: (person: RoomParticipant) => void }) {
  const { t } = useInternationalization();
  const presentIds = new Set(room.presence.map((person) => person.publicId));
  const people = [...room.participants].sort((a, b) => Number(presentIds.has(b.publicId)) - Number(presentIds.has(a.publicId)));
  return (
    <ul className="flex flex-col">
      {people.map((person) => {
        const here = presentIds.has(person.publicId);
        const pickable = Boolean(onPick) && person.publicId !== myId;
        const content = (
          <>
            <span className="relative">
              <GuestAvatar avatarId={person.avatarId} nickname={person.nickname} size={40} decorative className={cx(!here && "opacity-60")} />
              <span className="absolute -bottom-0.5 -inset-e-0.5 rounded-full bg-surface p-0.75">
                <StatusDot tone={here ? "ok" : "unknown"} size="sm" />
              </span>
            </span>
            <span className="min-w-0 flex-1">
              <span className="flex items-center gap-1.5">
                <span className="truncate text-[15px] font-bold text-fg">{person.nickname}</span>
                {person.publicId === myId ? <Badge>{t("rooms.room.you")}</Badge> : null}
                {person.role === "host" ? <Badge tone="feature">{t("rooms.room.host")}</Badge> : null}
              </span>
              <span className={cx("text-[13px] font-semibold", here ? "text-ok-fg" : "text-muted")}>{t(here ? "rooms.room.here" : "rooms.room.away")}</span>
            </span>
            {pickable ? <Icon name="forward" size={18} strokeWidth={2.2} className="shrink-0 text-muted rtl:-scale-x-100" /> : null}
          </>
        );
        return (
          <li key={person.publicId} className="border-b border-line last:border-b-0">
            {pickable ? (
              <button
                type="button"
                onClick={() => onPick?.(person)}
                aria-haspopup="dialog"
                aria-label={t("safety.openPerson", { name: person.nickname })}
                className="-mx-2 flex w-[calc(100%+1rem)] items-center gap-3 rounded-[var(--radius-control)] px-2 py-2.5 text-start hover:bg-elevated"
              >
                {content}
              </button>
            ) : (
              <div className="flex items-center gap-3 py-2.5">{content}</div>
            )}
          </li>
        );
      })}
    </ul>
  );
}

export function PeopleSheet({ open, onClose, room, myId, onPick }: { open: boolean; onClose: () => void; room: LiveRoom; myId: string | undefined; onPick?: (person: RoomParticipant) => void }) {
  const { t } = useInternationalization();
  const titleId = useId();
  return (
    <Sheet open={open} onClose={onClose} labelledBy={titleId}>
      <div className="flex flex-col gap-3 pb-4 md:pb-0">
        <div>
          <h2 id={titleId} className="text-xl font-extrabold tracking-[-0.015em] text-fg">
            {t("rooms.room.who")}
          </h2>
          <p className="mt-1 text-sm text-muted">{t("rooms.seatsTaken", { count: room.room.occupancy, capacity: room.room.capacity })}</p>
          <SeatDots occupancy={room.room.occupancy} capacity={room.room.capacity} className="mt-2" />
          {onPick && room.participants.length > 1 ? <p className="mt-2 text-[13px] font-semibold text-muted">{t("safety.tapHint")}</p> : null}
        </div>
        <PeopleList room={room} myId={myId} onPick={onPick} />
        <Button variant="secondary" size="lg" onClick={onClose} data-autofocus>
          {t("rooms.room.close")}
        </Button>
      </div>
    </Sheet>
  );
}

/** Room details: name, type and time left; for a private room the invite (or a new one, if you're the host); for its host, "Close the room for everyone". */
export function InfoSheet({ open, onClose, room, isHost, onClosed }: { open: boolean; onClose: () => void; room: LiveRoom; isHost: boolean; onClosed: () => void }) {
  const { t, format } = useInternationalization();
  const titleId = useId();
  const close = useCloseRoom();
  const reissue = useReissueInvitation();
  const [confirming, setConfirming] = useState(false);
  const [reissuing, setReissuing] = useState(false);
  const { room: summary } = room;
  const isPrivate = summary.type === "private";
  const [issued, setIssued] = useState<string | null>(null);
  const token = isPrivate ? (issued ?? inviteToken(summary.publicId)) : null;

  const dismiss = () => {
    setConfirming(false);
    setReissuing(false);
    close.reset();
    reissue.reset();
    onClose();
  };

  return (
    <Sheet open={open} onClose={dismiss} labelledBy={titleId}>
      <div className="flex flex-col gap-4 pb-4 md:pb-0">
        <div className="flex items-center gap-3.5">
          <DoorTile publicId={summary.publicId} title={summary.title} size={48} />
          <div className="min-w-0">
            <h2 id={titleId} className="truncate text-xl font-extrabold tracking-[-0.015em] text-fg">
              {summary.title}
            </h2>
            <p className="text-sm text-muted">
              {t(isPrivate ? "rooms.private" : summary.type === "matched" ? "rooms.matched" : "rooms.public")} {"·"} {t("rooms.closesIn", { time: timeLeft(summary.expiresAt, format) })}
            </p>
          </div>
        </div>

        {isPrivate ? (
          token ? (
            <InviteTicket token={token} roomTitle={summary.title} />
          ) : (
            <p className="rounded-card bg-elevated p-3.5 text-sm leading-relaxed text-muted">{t(isHost ? "rooms.room.inviteGoneHost" : "rooms.room.inviteGone")}</p>
          )
        ) : (
          <>
            <PublicRoomTicket publicId={summary.publicId} roomTitle={summary.title} />
            <p className="rounded-card bg-elevated p-3.5 text-sm leading-relaxed text-muted">{t("rooms.room.publicNote")}</p>
          </>
        )}

        {isPrivate && isHost ? (
          reissuing ? (
            <div role="group" className="flex flex-col gap-2.5 rounded-card border border-line bg-elevated p-3.5">
              <p className="text-sm font-semibold leading-relaxed text-fg">{t("rooms.room.reissueConfirm")}</p>
              {reissue.isError ? (
                <p role="alert" className="text-sm font-bold text-danger-fg">
                  {t("rooms.room.reissueError")}
                </p>
              ) : null}
              <div className="flex gap-2">
                <Button
                  loading={reissue.isPending}
                  onClick={() =>
                    reissue.mutate(summary.publicId, {
                      onSuccess: (created) => {
                        if (created.invitationToken) setIssued(created.invitationToken);
                        setReissuing(false);
                      },
                    })
                  }
                  className="flex-1"
                >
                  {t("rooms.room.reissueYes")}
                </Button>
                <Button variant="secondary" onClick={() => setReissuing(false)} className="flex-1">
                  {t("rooms.create.cancel")}
                </Button>
              </div>
            </div>
          ) : (
            <Button variant="secondary" size="lg" onClick={() => setReissuing(true)}>
              {t("rooms.room.reissueInvite")}
            </Button>
          )
        ) : null}

        {isPrivate && isHost ? (
          confirming ? (
            <div role="group" className="flex flex-col gap-2.5 rounded-card border border-danger/40 bg-danger-soft p-3.5">
              <p className="text-sm font-semibold leading-relaxed text-danger-fg">{t("rooms.room.closeConfirm")}</p>
              {close.isError ? (
                <p role="alert" className="text-sm font-bold text-danger-fg">
                  {t("rooms.room.closeError")}
                </p>
              ) : null}
              <div className="flex gap-2">
                <Button variant="danger" loading={close.isPending} onClick={() => close.mutate(summary.publicId, { onSuccess: onClosed })} className="flex-1">
                  {t("rooms.room.closeYes")}
                </Button>
                <Button variant="secondary" onClick={() => setConfirming(false)} className="flex-1">
                  {t("rooms.create.cancel")}
                </Button>
              </div>
            </div>
          ) : (
            <Button variant="danger-outline" size="lg" onClick={() => setConfirming(true)}>
              {t("rooms.room.closeRoom")}
            </Button>
          )
        ) : null}

        <Button variant="secondary" size="lg" onClick={dismiss} data-autofocus={token ? undefined : true}>
          {t("rooms.room.close")}
        </Button>
      </div>
    </Sheet>
  );
}
