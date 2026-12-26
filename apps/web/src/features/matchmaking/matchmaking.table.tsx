"use client";

import type { ReactNode } from "react";
import { GuestAvatar } from "@/features/guest/guest.avatar";
import { cx } from "@/lib/lib.cx";
import type { MatchWaitingGuest } from "./matchmaking.api";

/** Seats evenly spaced around a circle, starting at the top. */
export function seatPositions(count: number, box: number, seat: number, radius: number): { x: number; y: number }[] {
  return Array.from({ length: count }, (_, index) => {
    const angle = -Math.PI / 2 + (index * 2 * Math.PI) / count;
    return { x: Math.round(box / 2 + radius * Math.cos(angle) - seat / 2), y: Math.round(box / 2 + radius * Math.sin(angle) - seat / 2) };
  });
}

type TableProps = {
  avatarId: string | null | undefined;
  nickname?: string | null;
  waiting?: MatchWaitingGuest[];
  myPublicId?: string | null;
  empty: number;
  dimmed?: boolean;
  large?: boolean;
};

/**
 * You at a table with the other people already waiting in this queue, then empty seats.
 * Only real waiters from the API are drawn; empty seats stay empty.
 */
export function MatchTable({ avatarId, nickname, waiting = [], myPublicId, empty, dimmed = false, large = false }: TableProps) {
  const box = large ? 340 : 250;
  const seat = large ? 44 : 34;
  const avatar = large ? 116 : 84;
  const others = waiting.filter((guest) => guest.publicId !== myPublicId);
  const seats = Math.max(empty, others.length);
  return (
    <div aria-hidden="true" className={cx("relative mx-auto shrink-0 transition-opacity", dimmed && "opacity-55")} style={{ width: box, height: box }}>
      <span className="animate-orbit absolute inset-0 rounded-full border-2 border-dashed border-line-strong" />
      <span className="animate-orbit-back absolute rounded-full border-2 border-dashed border-line" style={{ inset: box * 0.176 }} />
      <span className="absolute rounded-full bg-sand-soft" style={{ inset: box * 0.312 }} />
      {seatPositions(seats, box, seat, box * 0.432).map((position, index) => {
        const guest = others[index];
        return guest ? (
          <span key={guest.publicId} className="absolute rounded-full shadow-[0_0_0_4px_var(--bg)]" style={{ left: position.x, top: position.y }}>
            <GuestAvatar avatarId={guest.avatarId} nickname={guest.nickname} size={seat} decorative className="block" />
          </span>
        ) : (
          <span
            key={`empty-${index}`}
            className="animate-seat absolute rounded-full border-2 border-dashed border-line-strong bg-bg"
            style={{ left: position.x, top: position.y, width: seat, height: seat, animationDelay: `${(index * 0.3).toFixed(1)}s` }}
          />
        );
      })}
      <span className="animate-bob absolute rounded-full shadow-[0_0_0_5px_var(--bg)]" style={{ left: (box - avatar) / 2, top: (box - avatar) / 2 }}>
        <GuestAvatar avatarId={avatarId} nickname={nickname} size={avatar} decorative className="block" />
      </span>
    </div>
  );
}

/** "You're in!": an open door with warm light, you standing in it, and a tick. */
export function MatchDoor({ avatarId, nickname }: { avatarId: string | null | undefined; nickname?: string | null }) {
  return (
    <div aria-hidden="true" className="relative mx-auto size-[250px] shrink-0">
      <svg width="250" height="250" viewBox="0 0 250 250" className="absolute inset-0">
        <path d="M72 234 L178 234 L214 250 L36 250 Z" className="fill-sand-soft" opacity="0.7" />
        <path d="M64 236 L64 96 A61 61 0 0 1 186 96 L186 236 Z" className="fill-elevated" />
        <path d="M74 234 L74 98 A51 51 0 0 1 176 98 L176 234 Z" className="fill-warm-soft" />
        <path d="M74 234 L74 98 A51 51 0 0 1 176 98 L176 234 Z" fill="none" className="stroke-line-strong" strokeWidth="5" />
        <path d="M74 234 L74 98 C73 64 65 45 57 41 C48 44 40 62 40 92 L40 247 Z" fill="#C77F60" />
        <path d="M74 234 L74 98 C73 64 65 45 57 41 C48 44 40 62 40 92 L40 247 Z" fill="none" stroke="#9C5F45" strokeWidth="3" strokeLinejoin="round" />
        <path d="M48 120 L66 112 M48 200 L66 194" stroke="#9C5F45" strokeWidth="3" strokeLinecap="round" />
        <circle cx="48" cy="160" r="4.5" fill="#F3F0E9" />
        <path d="M30 236 H220" className="stroke-line-strong" strokeWidth="4" strokeLinecap="round" />
        <path d="M206 54v14M199 61h14M24 34v10M19 39h10M214 150v10M209 155h10" className="animate-arrive stroke-warm" strokeWidth="3" strokeLinecap="round" />
      </svg>
      <span className="animate-arrive absolute left-[87px] top-[146px] rounded-full">
        <GuestAvatar avatarId={avatarId} nickname={nickname} size={76} decorative className="block" />
      </span>
      <span className="animate-arrive absolute left-[162px] top-10 grid size-[42px] place-items-center rounded-full bg-ok text-on-accent shadow-[0_0_0_5px_var(--bg)]">
        <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="3" strokeLinecap="round" strokeLinejoin="round">
          <path d="M5 12.5l4.5 4.5L19 7.5" />
        </svg>
      </span>
    </div>
  );
}

/** A smaller empty table with a badge, for searches that ended without a group. */
export function EndedTable({ avatarId, nickname, badge }: { avatarId: string | null | undefined; nickname?: string | null; badge: ReactNode }) {
  return (
    <div aria-hidden="true" className="relative mx-auto size-[200px] shrink-0">
      <span className="absolute inset-0 rounded-full border-2 border-dashed border-line-strong" />
      <span className="absolute inset-[52px] rounded-full bg-sand-soft" />
      {seatPositions(5, 200, 30, 86).map((position, index) => (
        <span key={index} className="absolute size-[30px] rounded-full border-2 border-dashed border-line-strong bg-bg" style={{ left: position.x, top: position.y }} />
      ))}
      <span className="absolute left-16 top-16">
        <GuestAvatar avatarId={avatarId} nickname={nickname} size={72} decorative className="block" />
      </span>
      <span className="absolute end-[22px] top-[18px] grid size-10 place-items-center rounded-full shadow-[0_0_0_4px_var(--bg)]">{badge}</span>
    </div>
  );
}
