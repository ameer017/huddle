"use client";

import { GuestAvatar } from "@/features/guest/guest.avatar";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import type { MessageKey } from "@/internationalization/internationalization.translate";
import { cx } from "@/lib/lib.cx";
import type { ActivityPhase, ActivitySnapshot } from "./activities.api";
import { activityById } from "./activities.catalog";
import { secondsLeft } from "./activities.view";

const phaseLabel: Partial<Record<ActivityPhase, MessageKey>> = {
  voting: "game.phase.voting",
  answering: "game.phase.answering",
  roles: "game.phase.roles",
  clues: "game.phase.clues",
  discussion: "game.phase.discussion",
  revealing: "game.phase.revealing",
};

/** Phases where people act, so the strip shows who's in. */
const acting: readonly ActivityPhase[] = ["voting", "answering", "clues"];

const RING = 2 * Math.PI * 20;

/** The countdown ring. Turns red in the last five seconds of a phase you act in. */
export function CountdownRing({ endsAt, total, now, talk }: { endsAt: string | null; total: number; now: number; talk: boolean }) {
  const { t } = useInternationalization();
  const left = secondsLeft(endsAt, now);
  if (left === null) return null;
  const fraction = total > 0 ? Math.min(1, left / total) : 0;
  const urgent = !talk && left <= 5;
  return (
    <div role="timer" aria-label={t("game.secondsLeft", { count: left })} className="relative size-12 shrink-0">
      <svg width="48" height="48" viewBox="0 0 48 48" aria-hidden="true" className="-rotate-90">
        <circle cx="24" cy="24" r="20" fill="none" strokeWidth="4" className="stroke-elevated" />
        <circle
          cx="24"
          cy="24"
          r="20"
          fill="none"
          strokeWidth="4"
          strokeLinecap="round"
          strokeDasharray={RING}
          strokeDashoffset={RING * (1 - fraction)}
          className={cx("transition-[stroke-dashoffset] duration-1000 ease-linear motion-reduce:transition-none", urgent ? "stroke-danger" : talk ? "stroke-ok" : "stroke-accent")}
        />
      </svg>
      <span aria-hidden="true" className="absolute inset-0 grid place-items-center text-[15px] font-extrabold tabular-nums text-fg">
        {left}
      </span>
    </div>
  );
}

/** How long each phase lasts, as the server plays it, so the ring starts full. */
export function phaseSeconds(snapshot: ActivitySnapshot): number {
  const { activity, phase } = snapshot;
  if (phase === "discussion") return activity === "impostor" ? 45 : 20;
  if (phase === "revealing") return activity === "impostor" ? 10 : 8;
  if (phase === "voting") return 20;
  if (phase === "answering") return 15;
  if (phase === "roles") return 8;
  if (phase === "clues") return 30;
  return 0;
}

/**
 * The strip above every game: the round, what's happening now, the countdown, and everyone playing,
 * each ticked once the server says they've answered.
 */
export function GameStrip({ snapshot, now, myId }: { snapshot: ActivitySnapshot; now: number; myId: string | undefined }) {
  const { t } = useInternationalization();
  const activity = activityById(snapshot.activity);
  const label = phaseLabel[snapshot.phase];
  const talk = snapshot.phase === "discussion";
  const showTicks = acting.includes(snapshot.phase);
  const done = snapshot.state.submittedCount;
  return (
    <div className="flex flex-col gap-2.5 px-4 pt-3 md:px-6 md:pt-5">
      <div className="flex items-center justify-between gap-3">
        <div className="flex min-w-0 flex-col gap-1.5">
          <p className="text-[12px] font-extrabold uppercase tracking-[0.08em] text-muted">
            {t("game.round", { round: snapshot.round, total: activity.rounds })}
            {label ? <span className={talk ? "text-accent" : undefined}>{` · ${t(label)}`}</span> : null}
          </p>
          <ol aria-hidden="true" className="flex gap-1">
            {Array.from({ length: activity.rounds }, (_, index) => (
              <li
                key={index}
                className={cx("h-1.5 w-5.5 rounded-full", index + 1 < snapshot.round ? "bg-ok" : index + 1 === snapshot.round ? "bg-accent" : "bg-elevated")}
              />
            ))}
          </ol>
        </div>
        <CountdownRing endsAt={snapshot.endsAt} total={phaseSeconds(snapshot)} now={now} talk={talk} />
      </div>
      <div className="flex items-center gap-2.5">
        <ul aria-label={t("game.playing", { count: snapshot.players.length })} className="flex flex-wrap gap-1.5">
          {snapshot.players.map((player) => {
            const name = player.publicId === myId ? t("game.you") : player.nickname;
            const ticked = showTicks && player.submitted;
            return (
              <li key={player.publicId} aria-label={ticked ? t("game.playerDone", { name }) : name} className="relative leading-none">
                <GuestAvatar avatarId={player.avatarId} nickname={player.nickname} size={30} decorative />
                {ticked ? (
                  <span aria-hidden="true" className="animate-pop-in absolute -bottom-0.5 -end-0.5 grid size-3.5 place-items-center rounded-full bg-ok text-on-accent ring-2 ring-bg">
                    <svg width="8" height="8" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="4" strokeLinecap="round" strokeLinejoin="round">
                      <path d="M5 12.5l4.5 4.5L19 7.5" />
                    </svg>
                  </span>
                ) : null}
              </li>
            );
          })}
        </ul>
        {showTicks ? <span className="text-[13px] font-bold text-muted">{t("game.answered", { done, of: snapshot.state.playerCount })}</span> : null}
      </div>
    </div>
  );
}
