"use client";

import { useEffect, useMemo, useRef } from "react";
import { GuestAvatar } from "@/features/guest/guest.avatar";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import type { PresenceGuest } from "./rooms.api";
import { buildFeed, type FeedItem, type LiveRoom } from "./rooms.live-state";
import { messageTime } from "./rooms.time";

/** Name colours, picked from each person's id, so you can tell people apart in a busy room. */
const nameTones = ["text-accent", "text-warm", "text-ok-fg", "text-sand-icon"] as const;
function nameTone(publicId: string): string {
  let hash = 0;
  for (const char of publicId) hash = (hash * 31 + char.charCodeAt(0)) >>> 0;
  return nameTones[hash % nameTones.length] ?? nameTones[0];
}

/** Messages from the same person in a row share one name and avatar. */
function startsGroup(items: FeedItem[], index: number): boolean {
  const item = items[index];
  const previous = items[index - 1];
  if (item?.type !== "message") return true;
  return previous?.type !== "message" || previous.message.senderPublicId !== item.message.senderPublicId;
}

function TypingRow({ typing }: { typing: PresenceGuest[] }) {
  const { t } = useInternationalization();
  const first = typing[0];
  if (!first) return null;
  const label = typing.length === 1 ? t("rooms.room.typingOne", { name: first.nickname }) : t("rooms.room.typingMany");
  return (
    <div className="flex items-end gap-2.5 ps-0.5">
      <GuestAvatar avatarId={first.avatarId} nickname={first.nickname} size={28} decorative />
      <div className="flex flex-col gap-1">
        <span className="text-[12px] font-semibold text-muted">{label}</span>
        <span aria-hidden="true" className="flex w-fit gap-1 rounded-2xl rounded-es-md bg-elevated px-3 py-2.5">
          {[0, 1, 2].map((dot) => (
            <span key={dot} className="animate-typing-dot size-1.5 rounded-full bg-muted" style={{ animationDelay: `${dot * 160}ms` }} />
          ))}
        </span>
      </div>
    </div>
  );
}

/**
 * The conversation: messages grouped by sender, your own on the end side, arrivals and departures as small pills,
 * and who's typing at the bottom. New lines are announced to screen readers.
 */
export function RoomFeed({ room, myId }: { room: LiveRoom; myId: string | undefined }) {
  const { t, locale } = useInternationalization();
  const items = useMemo(() => buildFeed(room), [room]);
  const typing = room.typing.filter((person) => person.publicId !== myId);
  const end = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const calm = window.matchMedia?.("(prefers-reduced-motion: reduce)").matches;
    end.current?.scrollIntoView({ block: "end", behavior: calm ? "auto" : "smooth" });
  }, [items.length, typing.length]);

  return (
    <div className="flex flex-col gap-1.5 px-4 py-4 md:px-6">
      <ol aria-live="polite" aria-relevant="additions" className="flex flex-col gap-1.5">
        {items.map((item, index) => {
          if (item.type === "notice") {
            const { guest, kind } = item.notice;
            return (
              <li key={item.key} className="animate-pop-in my-1.5 flex justify-center">
                <span className="inline-flex items-center gap-1.5 rounded-full bg-elevated py-1 pe-3 ps-1 text-[12px] font-semibold text-muted">
                  <GuestAvatar avatarId={guest.avatarId} nickname={guest.nickname} size={20} decorative />
                  {t(kind === "joined" ? "rooms.room.joined" : "rooms.room.left", { name: guest.nickname })}
                </span>
              </li>
            );
          }
          const { message } = item;
          const mine = message.senderPublicId === myId;
          const first = startsGroup(items, index);
          return (
            <li key={item.key} className={cx("animate-pop-in flex items-end gap-2.5", mine && "flex-row-reverse", first && index > 0 && "mt-2.5")}>
              {mine ? null : first ? (
                <GuestAvatar avatarId={message.avatarId} nickname={message.nickname} size={28} decorative />
              ) : (
                <span aria-hidden="true" className="w-7 shrink-0" />
              )}
              <div className={cx("flex max-w-[78%] flex-col gap-1", mine && "items-end")}>
                {first && !mine ? <span className={cx("ps-1 text-[12px] font-extrabold", nameTone(message.senderPublicId))}>{message.nickname}</span> : null}
                <p
                  className={cx(
                    "whitespace-pre-wrap wrap-break-word rounded-2xl px-3.5 py-2 text-[15px] leading-snug",
                    mine ? "rounded-ee-md bg-accent-fill text-on-accent" : "rounded-es-md bg-elevated text-fg",
                    message.pendingId && "opacity-70",
                  )}
                >
                  {mine ? null : <span className="sr-only">{`${message.nickname}: `}</span>}
                  {message.body}
                </p>
                <time dateTime={message.createdAt} className="px-1 text-[11px] text-faint">
                  {messageTime(message.createdAt, locale)}
                </time>
              </div>
            </li>
          );
        })}
      </ol>
      <TypingRow typing={typing} />
      <div ref={end} />
    </div>
  );
}
