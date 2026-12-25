"use client";

import { Button } from "@/components/ui/ui.button";
import { GuestAvatar } from "@/features/guest/guest.avatar";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import type { ActivityPlayer, ActivitySnapshot } from "./activities.api";
import { ranked } from "./activities.view";

/** Podium heights and avatar sizes for 2nd, 1st, 3rd, left to right. */
const podium = [
  { place: 2, height: "h-23", size: 48, fill: "bg-elevated text-fg", ring: "ring-line-strong" },
  { place: 1, height: "h-31", size: 60, fill: "bg-accent-fill text-on-accent", ring: "ring-accent" },
  { place: 3, height: "h-17.5", size: 44, fill: "bg-sand-soft text-fg", ring: "ring-line-strong" },
] as const;

/**
 * Game over: the podium and everyone's final score, straight from the server.
 * Would You Rather has no scores, so it thanks everyone instead.
 */
export function ResultsPanel({
  snapshot,
  myId,
  canStart,
  starting,
  error,
  onAgain,
  onClose,
}: {
  snapshot: ActivitySnapshot;
  myId: string | undefined;
  canStart: boolean;
  starting: boolean;
  error: string | null;
  onAgain: () => void;
  onClose: () => void;
}) {
  const { t } = useInternationalization();
  const order = ranked(snapshot.players);
  const scored = order.some((player) => player.score > 0);
  const top = order[0];
  const tie = scored && order.length > 1 && order[1]?.score === top?.score;
  const name = (player: ActivityPlayer) => (player.publicId === myId ? t("game.you") : player.nickname);
  const title = !scored ? t("game.results.kicker") : tie ? t("game.results.tie") : top?.publicId === myId ? t("game.results.youWin") : t("game.results.winner", { name: top?.nickname ?? "" });
  const rest = scored ? order.slice(3) : order;

  return (
    <div className="flex flex-1 flex-col items-center gap-1.5 px-5 pb-4 pt-4.5 text-center md:mx-auto md:w-full md:max-w-lg">
      {scored ? <p className="text-[13px] font-extrabold uppercase tracking-[0.08em] text-warm">{t("game.results.kicker")}</p> : null}
      <h2 className="text-[28px] font-extrabold leading-tight tracking-[-0.025em] text-fg">{title}</h2>
      <p className="text-[15px] text-muted">{scored ? t("game.results.body") : t("game.results.noScores")}</p>

      {scored ? (
        <ol aria-label={t("game.results.podium")} className="mt-4 grid w-full grid-cols-3 items-end gap-2">
          {podium.map((step) => {
            const player = order[step.place - 1];
            if (!player) return <li key={step.place} aria-hidden="true" />;
            return (
              <li key={step.place} className="animate-rise flex flex-col items-center gap-2">
                <GuestAvatar avatarId={player.avatarId} nickname={player.nickname} size={step.size} decorative className={cx("ring-3", step.ring)} />
                <span className="max-w-full truncate text-[13px] font-extrabold text-fg">{name(player)}</span>
                <span className={cx("flex w-full flex-col items-center gap-0.5 rounded-t-2xl rounded-b-md pt-2.5", step.height, step.fill)}>
                  <span className="text-[22px] font-extrabold">{step.place}</span>
                  <span className="text-[13px] font-extrabold tabular-nums">{player.score}</span>
                </span>
              </li>
            );
          })}
        </ol>
      ) : null}

      {rest.length > 0 ? (
        <ul className="mt-2.5 flex w-full flex-col gap-1.5">
          {rest.map((player) => (
            <li key={player.publicId} className="flex items-center gap-2.5 rounded-[14px] border border-line bg-surface px-3 py-2 text-start">
              {scored ? <span className="w-4.5 text-sm font-extrabold text-muted">{order.indexOf(player) + 1}</span> : null}
              <GuestAvatar avatarId={player.avatarId} nickname={player.nickname} size={26} decorative />
              <span className="flex-1 text-sm font-bold text-fg">{name(player)}</span>
              {scored ? <span className="text-sm font-extrabold tabular-nums text-fg">{player.score}</span> : null}
            </li>
          ))}
        </ul>
      ) : null}

      <div className="mt-auto flex w-full flex-col gap-2 pt-4">
        {error ? (
          <p role="alert" className="rounded-[var(--radius-control)] bg-danger-soft px-3 py-2 text-[13px] font-semibold text-danger-fg">
            {error}
          </p>
        ) : null}
        {canStart ? (
          <Button size="lg" onClick={onAgain} loading={starting}>
            {t("game.results.again")}
          </Button>
        ) : (
          <p className="text-[13px] font-semibold text-muted">{t("game.ready.waitHost")}</p>
        )}
        <Button variant="secondary" size="lg" onClick={onClose}>
          {t("game.results.backToChat")}
        </Button>
      </div>
    </div>
  );
}

/** The game ended early because too many people left. */
export function StoppedPanel({
  avatarId,
  canStart,
  starting,
  error,
  onAgain,
  onClose,
}: {
  avatarId: string | null | undefined;
  canStart: boolean;
  starting: boolean;
  error: string | null;
  onAgain: () => void;
  onClose: () => void;
}) {
  const { t } = useInternationalization();
  return (
    <div className="flex flex-1 flex-col items-center justify-center gap-3.5 px-7 py-6 text-center md:mx-auto md:max-w-md">
      <div aria-hidden="true" className="relative h-30 w-42.5">
        <span className="absolute start-12.5 top-4.5 size-17.5 rounded-full bg-sand-soft" />
        <span className="absolute start-4.5 top-12.5 size-8 rounded-full border-2 border-dashed border-line-strong bg-bg" />
        <span className="absolute end-4.5 top-12.5 size-8 rounded-full border-2 border-dashed border-line-strong bg-bg" />
        <span className="absolute start-17 bottom-1.5 size-8 rounded-full border-2 border-dashed border-line-strong bg-bg" />
        <span className="absolute start-15 top-0">
          <GuestAvatar avatarId={avatarId} size={48} decorative />
        </span>
      </div>
      <h2 className="text-[25px] font-extrabold leading-tight tracking-[-0.02em] text-fg">{t("game.stopped.title")}</h2>
      <p className="text-[15px] leading-normal text-muted">{t("game.stopped.body")}</p>
      <div className="mt-2 flex w-full flex-col gap-2">
        {error ? (
          <p role="alert" className="rounded-[var(--radius-control)] bg-danger-soft px-3 py-2 text-[13px] font-semibold text-danger-fg">
            {error}
          </p>
        ) : null}
        {canStart ? (
          <Button size="lg" onClick={onAgain} loading={starting}>
            {t("game.results.again")}
          </Button>
        ) : (
          <p className="text-[13px] font-semibold text-muted">{t("game.ready.waitHost")}</p>
        )}
        <Button variant="secondary" size="lg" onClick={onClose}>
          {t("game.results.backToChat")}
        </Button>
      </div>
    </div>
  );
}
