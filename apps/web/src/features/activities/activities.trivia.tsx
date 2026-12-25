"use client";

import { GuestAvatar } from "@/features/guest/guest.avatar";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import type { ActivitySnapshot, TriviaState } from "./activities.api";
import { playerIndex } from "./activities.view";

const letters = ["A", "B", "C", "D", "E", "F"];

function Mark({ kind, label }: { kind: "right" | "wrong"; label: string }) {
  return (
    <span role="img" aria-label={label} className={cx("grid size-6.5 shrink-0 place-items-center rounded-full text-on-accent", kind === "right" ? "bg-ok" : "bg-danger")}>
      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="3.4" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        <path d={kind === "right" ? "M5 12.5l4.5 4.5L19 7.5" : "M6 6l12 12M18 6L6 18"} />
      </svg>
    </span>
  );
}

/** The scores so far, from the server. Your own row is highlighted. */
export function Leaderboard({ snapshot, scores, myId }: { snapshot: ActivitySnapshot; scores: { publicId: string; score: number }[]; myId: string | undefined }) {
  const { t } = useInternationalization();
  const players = playerIndex(snapshot.players);
  const rows = scores.flatMap((row) => {
    const player = players.get(row.publicId);
    return player ? [{ ...row, player }] : [];
  });
  if (rows.length === 0) return null;
  return (
    <section aria-label={t("game.trivia.leaderboard")}>
      <ol className="grid grid-cols-2 gap-2 md:grid-cols-4">
        {rows.map((row, index) => {
          const mine = row.publicId === myId;
          return (
            <li key={row.publicId} className={cx("flex items-center gap-2 rounded-[14px] border px-2.5 py-2", mine ? "border-accent bg-accent-soft" : "border-line bg-surface")}>
              <span className="w-4 text-[13px] font-extrabold text-muted">{index + 1}</span>
              <GuestAvatar avatarId={row.player.avatarId} nickname={row.player.nickname} size={26} decorative />
              <span className="min-w-0 flex-1 truncate text-[13px] font-extrabold text-fg">{mine ? t("game.you") : row.player.nickname}</span>
              <span className="text-[13px] font-extrabold tabular-nums text-fg">{t("game.trivia.points", { score: row.score })}</span>
            </li>
          );
        })}
      </ol>
    </section>
  );
}

/**
 * Trivia: the question and its answers. The server says which is right only at the reveal,
 * so the screen never knows the answer while you're choosing.
 */
export function TriviaRound({
  snapshot,
  state,
  myId,
  onAnswer,
  sending,
  compact,
}: {
  snapshot: ActivitySnapshot;
  state: TriviaState;
  myId: string | undefined;
  onAnswer: (optionIndex: number) => void;
  sending: boolean;
  compact: boolean;
}) {
  const { t } = useInternationalization();
  const players = playerIndex(snapshot.players);
  const revealed = state.correctIndex !== null;
  const open = snapshot.phase === "answering" && state.myAnswer === null;
  const answers = state.answers ?? [];
  const correctCount = answers.filter((answer) => answer.correct).length;
  const iGotIt = revealed && state.myAnswer === state.correctIndex;

  let note: string | null = null;
  let noteTone = "text-muted";
  if (snapshot.phase === "answering") note = state.myAnswer === null ? t("game.trivia.hint") : t("game.trivia.locked");
  else if (revealed && snapshot.phase === "revealing") {
    note = state.myAnswer === null ? t("game.trivia.missed") : iGotIt ? t("game.trivia.right") : t("game.trivia.wrong");
    if (iGotIt) noteTone = "text-ok-fg";
  }

  return (
    <div className="flex flex-col gap-3 px-4 pb-3 pt-3.5 md:px-6">
      <h2 className={cx("font-extrabold leading-tight tracking-[-0.02em] text-fg", compact ? "text-[19px]" : "text-[23px] md:text-[28px]")}>{state.prompt}</h2>

      {compact && revealed ? (
        <div className="flex items-center gap-3 rounded-2xl bg-ok-soft px-3 py-2.5 text-ok-fg">
          <Mark kind="right" label={t("game.trivia.rightAnswer")} />
          <span className="flex-1 text-[15px] font-extrabold">{state.options[state.correctIndex ?? 0]}</span>
          <span className="text-[13px] font-bold">{t("game.trivia.gotIt", { count: correctCount, of: snapshot.players.length })}</span>
        </div>
      ) : (
        <div role="radiogroup" aria-label={t("game.trivia.answers")} className="grid gap-2 md:grid-cols-2">
          {state.options.map((option, index) => {
            const mine = state.myAnswer === index;
            const right = revealed && index === state.correctIndex;
            const wrongMine = revealed && mine && !right;
            const who = revealed ? answers.filter((answer) => answer.optionIndex === index).flatMap((answer) => players.get(answer.publicId) ?? []) : [];
            const dim = (state.myAnswer !== null && !revealed && !mine) || (revealed && !right && !mine);
            return (
              <button
                key={`${index}-${option}`}
                type="button"
                role="radio"
                aria-checked={mine}
                aria-disabled={!open || sending}
                onClick={() => open && !sending && onAnswer(index)}
                className={cx(
                  "flex min-h-14.5 items-center gap-3 rounded-2xl border-[1.5px] py-2 pe-3 ps-2 text-start transition-[border-color,opacity,transform] active:scale-[0.99]",
                  right ? "border-ok bg-ok-soft" : wrongMine ? "border-danger bg-danger-soft" : mine ? "border-accent bg-accent-soft" : "border-line bg-surface",
                  open && "hover:border-accent",
                  dim && "opacity-60",
                  !open && "cursor-default",
                )}
              >
                <span
                  className={cx(
                    "grid size-9.5 shrink-0 place-items-center rounded-[11px] text-[15px] font-extrabold",
                    right ? "bg-ok text-on-accent" : wrongMine ? "bg-danger text-on-accent" : mine ? "bg-accent-fill text-on-accent" : "bg-elevated text-fg",
                  )}
                >
                  {letters[index] ?? index + 1}
                </span>
                <span className="min-w-0 flex-1 text-base font-extrabold text-fg">{option}</span>
                {who.length > 0 ? (
                  <span className="flex -space-x-1.5 rtl:space-x-reverse">
                    {who.map((player) => (
                      <GuestAvatar key={player.publicId} avatarId={player.avatarId} nickname={player.nickname} size={22} decorative className="ring-2 ring-surface" />
                    ))}
                  </span>
                ) : null}
                {right ? <Mark kind="right" label={t("game.trivia.rightAnswer")} /> : wrongMine ? <Mark kind="wrong" label={t("game.trivia.yourAnswer")} /> : null}
              </button>
            );
          })}
        </div>
      )}

      {compact || (revealed && snapshot.phase !== "answering") ? <Leaderboard snapshot={snapshot} scores={state.leaderboard} myId={myId} /> : null}

      {note ? (
        <p role="status" className={cx("text-center text-sm font-bold", noteTone)}>
          {note}
        </p>
      ) : null}
    </div>
  );
}
