"use client";

import { GuestAvatar } from "@/features/guest/guest.avatar";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import type { ActivitySnapshot, WouldYouRatherState } from "./activities.api";
import { playerIndex } from "./activities.view";

type Side = "a" | "b";

/**
 * Would You Rather: two big sides. Votes stay hidden until the server reveals them;
 * then each side fills to its share, with who picked it.
 */
export function WouldYouRatherRound({
  snapshot,
  state,
  onVote,
  sending,
  compact,
}: {
  snapshot: ActivitySnapshot;
  state: WouldYouRatherState;
  onVote: (vote: Side) => void;
  sending: boolean;
  compact: boolean;
}) {
  const { t, format } = useInternationalization();
  const players = playerIndex(snapshot.players);
  const revealed = state.votesA !== null && state.votesB !== null;
  const open = snapshot.phase === "voting" && state.myVote === null;
  const total = (state.votesA ?? 0) + (state.votesB ?? 0);
  const sides: { side: Side; text: string; count: number }[] = [
    { side: "a", text: state.optionA, count: state.votesA ?? 0 },
    { side: "b", text: state.optionB, count: state.votesB ?? 0 },
  ];

  let note: string | null = null;
  if (snapshot.phase === "voting") note = state.myVote ? t("game.wyr.locked") : t("game.wyr.hidden");
  else if (revealed && state.myVote === null && !compact) note = t("game.wyr.missed");

  return (
    <div className="flex flex-col gap-2.5 px-4 pb-3 pt-3.5 md:px-6">
      <p className="text-[13px] font-extrabold uppercase tracking-[0.08em] text-warm">{t("game.wyr.kicker")}</p>
      {state.prompt && !/^would you rather/i.test(state.prompt.trim()) ? <p className="text-[15px] font-bold text-fg">{state.prompt}</p> : null}
      <div role="group" aria-label={t("game.wyr.kicker")} className={cx("relative flex flex-col", compact ? "gap-2" : "gap-3")}>
        {sides.map(({ side, text, count }) => {
          const mine = state.myVote === side;
          const share = total > 0 ? count / total : 0;
          const voters = (state.votes ?? []).filter((vote) => vote.vote === side).flatMap((vote) => players.get(vote.publicId) ?? []);
          return (
            <button
              key={side}
              type="button"
              aria-pressed={mine}
              aria-disabled={!open || sending}
              onClick={() => open && !sending && onVote(side)}
              className={cx(
                "relative flex flex-col justify-center gap-2 overflow-hidden rounded-[22px] px-4.5 py-4 text-start text-cream transition-[transform,opacity] active:scale-[0.99]",
                side === "a" ? "bg-game-a" : "bg-game-b",
                compact ? "min-h-24" : revealed ? "min-h-36" : "min-h-40",
                state.myVote && !mine && !revealed && "opacity-55",
                mine && "ring-[3px] ring-offset-[3px] ring-offset-bg",
                mine && (side === "a" ? "ring-game-a" : "ring-game-b"),
                !open && "cursor-default",
              )}
            >
              {revealed ? (
                <span aria-hidden="true" className="animate-grow absolute inset-y-0 start-0 bg-cream/16" style={{ width: `${Math.round(share * 100)}%` }} />
              ) : null}
              <span className="relative flex items-center justify-between gap-2.5">
                <span className="grid size-7.5 place-items-center rounded-[10px] bg-cream/20 text-[15px] font-extrabold">{side.toUpperCase()}</span>
                {mine ? (
                  <span className="animate-pop-in inline-flex h-7 items-center gap-1.5 rounded-full bg-cream px-2.5 text-[12px] font-extrabold text-slate">
                    <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="3.4" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                      <path d="M5 12.5l4.5 4.5L19 7.5" />
                    </svg>
                    {t("game.wyr.yourPick")}
                  </span>
                ) : null}
                {revealed ? <span className="text-[26px] font-extrabold tabular-nums">{format.number(share, { style: "percent" })}</span> : null}
              </span>
              <span className={cx("relative font-extrabold leading-tight tracking-[-0.01em]", compact ? "text-[17px]" : "text-[21px]")}>{text}</span>
              {revealed ? (
                <span className="relative flex items-center gap-2 text-[13px] font-bold">
                  {voters.length > 0 ? (
                    <span className="flex -space-x-1.5 rtl:space-x-reverse">
                      {voters.map((voter) => (
                        <GuestAvatar key={voter.publicId} avatarId={voter.avatarId} nickname={voter.nickname} size={24} decorative className={cx("ring-2", side === "a" ? "ring-game-a" : "ring-game-b")} />
                      ))}
                    </span>
                  ) : null}
                  {t("game.wyr.votes", { count })}
                </span>
              ) : null}
            </button>
          );
        })}
        <span
          aria-hidden="true"
          className="absolute start-1/2 top-1/2 grid size-10 -translate-x-1/2 -translate-y-1/2 place-items-center rounded-full bg-bg text-[13px] font-extrabold tracking-[0.04em] text-fg ring-4 ring-bg rtl:translate-x-1/2"
        >
          {t("game.wyr.or")}
        </span>
      </div>
      {note ? (
        <p role="status" className="text-center text-sm font-bold text-muted">
          {note}
        </p>
      ) : null}
    </div>
  );
}
