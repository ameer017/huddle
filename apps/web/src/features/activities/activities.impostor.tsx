"use client";

import { useId, useState, type FormEvent } from "react";
import { Button } from "@/components/ui/ui.button";
import { Icon } from "@/components/ui/ui.icon";
import { GuestAvatar } from "@/features/guest/guest.avatar";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import type { ActivitySnapshot, ImpostorState } from "./activities.api";
import { playerIndex } from "./activities.view";

/** Mox, the impostor game's mascot, in each of its moments. */
export const impostorArt = {
  mystery: "/activities/impostor/impostor.mystery.webp",
  civilian: "/activities/impostor/impostor.civilian.webp",
  impostor: "/activities/impostor/impostor.impostor.webp",
  detective: "/activities/impostor/impostor.detective.webp",
  caught: "/activities/impostor/impostor.caught.webp",
  gotAway: "/activities/impostor/impostor.got-away.webp",
} as const;

/** One word, up to 40 letters: the same rule the server checks. */
export const CLUE_MAX = 40;
export function clueProblem(clue: string): "clueLength" | "clueOneWord" | null {
  const trimmed = clue.trim();
  if (trimmed.length === 0 || trimmed.length > CLUE_MAX) return "clueLength";
  if (/\s/.test(trimmed)) return "clueOneWord";
  return null;
}

function Art({ src, size, className }: { src: string; size: number; className?: string }) {
  // Plain img: these are small local WebPs with fixed sizes, no layout shift to manage.
  // eslint-disable-next-line @next/next/no-img-element
  return <img src={src} alt="" width={size} height={size} className={cx("shrink-0 object-cover", className)} style={{ width: size, height: size }} />;
}

/** Your secret card. Hidden until you tap, and you can hide it again. Only your own role is ever on this device. */
function RoleCard({ state }: { state: ImpostorState }) {
  const { t } = useInternationalization();
  const [shown, setShown] = useState(false);
  const impostor = state.myRole === "impostor";
  const card = !shown
    ? { bg: "bg-game-card", art: impostorArt.mystery, kicker: t("game.impostor.secretCard"), title: t("game.impostor.tapToLook"), body: t("game.impostor.keepHidden") }
    : impostor
      ? { bg: "bg-game-impostor", art: impostorArt.impostor, kicker: t("game.impostor.impostorKicker"), title: t("game.impostor.impostorTitle"), body: t("game.impostor.impostorBody") }
      : { bg: "bg-game-civilian", art: impostorArt.civilian, kicker: t("game.impostor.civilianKicker"), title: state.myWord ?? "", body: t("game.impostor.civilianBody") };
  return (
    <div className="flex flex-1 flex-col gap-3.5 px-5 pb-4 pt-4 md:mx-auto md:w-full md:max-w-md">
      <div aria-live="polite" className={cx("animate-rise flex flex-1 flex-col items-center justify-center gap-2.5 rounded-[26px] px-5 pb-5 pt-4.5 text-center text-cream", card.bg)}>
        <Art src={card.art} size={176} className="rounded-[26px]" />
        <p className="text-[13px] font-extrabold uppercase tracking-[0.08em]">{card.kicker}</p>
        <p className="text-[32px] font-extrabold leading-[1.1] tracking-[-0.03em]">{card.title}</p>
        {shown && state.category ? (
          <p className="inline-flex h-7.5 items-center rounded-full bg-cream/16 px-3 text-[13px] font-extrabold">{t("game.impostor.category", { category: state.category })}</p>
        ) : null}
        <p className="max-w-[280px] text-[15px] font-semibold leading-normal">{card.body}</p>
      </div>
      <Button size="lg" onClick={() => setShown((value) => !value)} aria-pressed={shown}>
        <Icon name="eye" size={18} strokeWidth={2.2} />
        {shown ? t("game.impostor.hide") : t("game.impostor.show")}
      </Button>
    </div>
  );
}

/** A reminder of your card while you play: the word for civilians, the category alone for the impostor. */
function CardReminder({ state }: { state: ImpostorState }) {
  const { t } = useInternationalization();
  const impostor = state.myRole === "impostor";
  return (
    <div className={cx("flex items-center gap-2.5 rounded-2xl px-3 py-2 text-cream", impostor ? "bg-game-impostor" : "bg-game-civilian")}>
      <Art src={impostor ? impostorArt.impostor : impostorArt.civilian} size={32} className="rounded-[10px]" />
      <span className="flex-1 text-sm font-bold">
        {impostor ? t("game.impostor.noWord") : t("game.impostor.yourWord")} {impostor ? null : <strong className="font-extrabold">{state.myWord}</strong>}
      </span>
      <span className="text-[12px] font-extrabold opacity-85">{state.category}</span>
    </div>
  );
}

function ClueForm({ state, onClue, sending, error }: { state: ImpostorState; onClue: (clue: string) => void; sending: boolean; error: string | null }) {
  const { t } = useInternationalization();
  const id = useId();
  const [clue, setClue] = useState("");
  const [problem, setProblem] = useState<"clueLength" | "clueOneWord" | null>(null);
  const sent = state.myClue !== null;
  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (sent || sending) return;
    const found = clueProblem(clue);
    setProblem(found);
    if (!found) onClue(clue.trim());
  };
  const message = problem ? t(problem === "clueLength" ? "game.errors.clueLength" : "game.errors.clueOneWord") : error;
  return (
    <form onSubmit={submit} className="flex flex-col gap-3.5 px-5 pb-4 pt-4 md:mx-auto md:w-full md:max-w-md" noValidate>
      <CardReminder state={state} />
      <div>
        <h2 className="text-2xl font-extrabold tracking-[-0.02em] text-fg">{t("game.impostor.clueTitle")}</h2>
        <p className="mt-1.5 text-[15px] leading-normal text-muted">{t("game.impostor.clueBody")}</p>
      </div>
      {sent ? (
        <p role="status" className="rounded-2xl bg-ok-soft px-4 py-3 text-[15px] font-bold text-ok-fg">
          {t("game.impostor.clueSent", { clue: state.myClue ?? "" })}
        </p>
      ) : (
        <>
          <div className="flex flex-col gap-1.5">
            <label htmlFor={`${id}-clue`} className="text-sm font-extrabold text-fg">
              {t("game.impostor.clueLabel")}
            </label>
            <input
              id={`${id}-clue`}
              value={clue}
              onChange={(event) => setClue(event.target.value)}
              maxLength={CLUE_MAX}
              autoComplete="off"
              autoCapitalize="none"
              spellCheck={false}
              aria-invalid={message ? true : undefined}
              aria-describedby={`${id}-help`}
              className="h-14 rounded-2xl border-[1.5px] border-accent bg-surface px-4 text-lg font-extrabold text-fg outline-none focus-visible:ring-2 focus-visible:ring-accent/40"
            />
            <p id={`${id}-help`} className={cx("text-[13px] font-semibold", message ? "text-danger-fg" : "text-muted")} role={message ? "alert" : undefined}>
              {message ?? t("game.impostor.clueHelp")}
            </p>
          </div>
          <Button type="submit" size="lg" loading={sending}>
            {t("game.impostor.sendClue")}
          </Button>
        </>
      )}
    </form>
  );
}

function ClueList({ snapshot, state, myId }: { snapshot: ActivitySnapshot; state: ImpostorState; myId: string | undefined }) {
  const { t } = useInternationalization();
  const clues = new Map((state.clues ?? []).map((clue) => [clue.publicId, clue.clue]));
  return (
    <section aria-labelledby="impostor-clues" className="flex flex-col gap-2 px-4 pb-3 pt-3 md:px-6">
      <h2 id="impostor-clues" className="text-[15px] font-extrabold text-fg">
        {t("game.impostor.clues")}
      </h2>
      <ul className="grid grid-cols-2 gap-1.5 md:grid-cols-3">
        {snapshot.players.map((player) => {
          const mine = player.publicId === myId;
          const clue = clues.get(player.publicId);
          return (
            <li key={player.publicId} className={cx("flex items-center gap-2 rounded-[14px] border border-line py-1.5 pe-2.5 ps-1.5", mine ? "bg-accent-soft" : "bg-surface")}>
              <GuestAvatar avatarId={player.avatarId} nickname={player.nickname} size={30} decorative />
              <span className="flex min-w-0 flex-col">
                <span className="truncate text-[11px] font-bold text-muted">{mine ? t("game.you") : player.nickname}</span>
                <span className={cx("truncate text-[15px] font-extrabold", clue ? "text-fg" : "text-faint")}>{clue ? `“${clue}”` : t("game.impostor.noClue")}</span>
              </span>
            </li>
          );
        })}
      </ul>
    </section>
  );
}

function VoteGrid({ snapshot, state, myId, onVote, sending }: { snapshot: ActivitySnapshot; state: ImpostorState; myId: string | undefined; onVote: (target: string) => void; sending: boolean }) {
  const { t } = useInternationalization();
  const [picked, setPicked] = useState<string | null>(null);
  const clues = new Map((state.clues ?? []).map((clue) => [clue.publicId, clue.clue]));
  const players = playerIndex(snapshot.players);
  const voted = state.myVote;
  const choice = voted ?? picked;
  const pickedName = choice ? (players.get(choice)?.nickname ?? "") : "";
  return (
    <div className="flex flex-1 flex-col gap-3 px-4 pb-4 pt-3.5 md:mx-auto md:w-full md:max-w-xl md:px-6">
      <div className="flex items-center gap-3.5">
        <Art src={impostorArt.detective} size={72} className="rounded-[20px]" />
        <div>
          <h2 className="text-[23px] font-extrabold tracking-[-0.02em] text-fg">{t("game.impostor.voteTitle")}</h2>
          <p className="mt-1 text-sm leading-snug text-muted">{t("game.impostor.voteBody")}</p>
        </div>
      </div>
      <div role="radiogroup" aria-label={t("game.impostor.voteTitle")} className="grid grid-cols-2 gap-2">
        {snapshot.players.map((player) => {
          const me = player.publicId === myId;
          const on = choice === player.publicId;
          const clue = clues.get(player.publicId);
          return (
            <button
              key={player.publicId}
              type="button"
              role="radio"
              aria-checked={on}
              aria-disabled={me || voted !== null}
              onClick={() => !me && voted === null && setPicked(player.publicId)}
              className={cx(
                "flex min-h-18 items-center gap-2.5 rounded-[18px] border-[1.5px] px-2.5 py-2 text-start transition-colors",
                on ? "border-accent bg-accent-soft" : "border-line bg-surface",
                me && "opacity-50",
                !me && voted === null && "hover:border-accent",
                (me || voted !== null) && "cursor-default",
              )}
            >
              <GuestAvatar avatarId={player.avatarId} nickname={player.nickname} size={40} decorative />
              <span className="flex min-w-0 flex-col gap-0.5">
                <span className="truncate text-sm font-extrabold text-fg">{me ? t("game.you") : player.nickname}</span>
                <span className="truncate text-[12px] font-bold text-muted">
                  {clue ? `“${clue}”` : t("game.impostor.noClue")}
                  {me ? ` · ${t("game.impostor.cantVoteSelf")}` : ""}
                </span>
              </span>
            </button>
          );
        })}
      </div>
      {voted ? (
        <p role="status" className="mt-auto rounded-2xl bg-elevated px-4 py-3 text-center text-[15px] font-bold text-fg">
          {t("game.impostor.voted", { name: pickedName })}
        </p>
      ) : (
        <Button size="lg" className="mt-auto" unavailable={!picked} loading={sending} onClick={() => picked && onVote(picked)}>
          {picked ? t("game.impostor.voteFor", { name: pickedName }) : t("game.impostor.pickSomeone")}
        </Button>
      )}
    </div>
  );
}

/** The unmasking: who it was, the word, and how everyone voted. */
function Unmask({ snapshot, state, myId }: { snapshot: ActivitySnapshot; state: ImpostorState; myId: string | undefined }) {
  const { t } = useInternationalization();
  const players = playerIndex(snapshot.players);
  const impostor = state.impostorPublicId ? players.get(state.impostorPublicId) : undefined;
  const caught = state.outcome === "civilians";
  const name = impostor ? (impostor.publicId === myId ? t("game.you") : impostor.nickname) : "";
  const tally = new Map<string, string[]>();
  for (const vote of state.votes ?? []) tally.set(vote.targetPublicId, [...(tally.get(vote.targetPublicId) ?? []), vote.publicId]);
  const rows = [...tally.entries()].sort((a, b) => b[1].length - a[1].length);
  return (
    <div className="flex flex-col items-center gap-2.5 px-5 pb-3 pt-3 text-center md:mx-auto md:w-full md:max-w-xl">
      <div className="relative h-[186px] w-[196px]">
        <Art src={caught ? impostorArt.caught : impostorArt.gotAway} size={170} className="animate-arrive absolute start-0 top-0 rounded-[30px]" />
        {impostor ? (
          <span className="animate-rise absolute bottom-0 end-0 flex flex-col items-center gap-1">
            <GuestAvatar avatarId={impostor.avatarId} nickname={impostor.nickname} size={58} decorative className="ring-4 ring-bg" />
            <span className="grid h-6 place-items-center rounded-full bg-warm-icon px-2.5 text-[11px] font-extrabold text-cream">{t("game.impostor.impostorBadge")}</span>
          </span>
        ) : null}
      </div>
      <p className={cx("text-[13px] font-extrabold uppercase tracking-[0.08em]", caught ? "text-ok-fg" : "text-warm")}>
        {t(caught ? "game.impostor.civiliansWin" : "game.impostor.impostorWins")}
      </p>
      <h2 className="text-[26px] font-extrabold leading-tight tracking-[-0.025em] text-fg">{t(caught ? "game.impostor.caught" : "game.impostor.gotAway", { name })}</h2>
      {state.word ? <p className="text-[15px] leading-normal text-muted">{t("game.impostor.word", { word: state.word })}</p> : null}
      {rows.length > 0 ? (
        <ul aria-label={t("game.impostor.votes")} className="mt-1.5 flex w-full flex-col gap-1.5">
          {rows.map(([target, voters]) => {
            const player = players.get(target);
            if (!player) return null;
            return (
              <li key={target} className="flex items-center gap-2.5 rounded-[14px] border border-line bg-surface px-3 py-2">
                <GuestAvatar avatarId={player.avatarId} nickname={player.nickname} size={28} decorative />
                <span className="flex-1 text-start text-sm font-extrabold text-fg">{target === myId ? t("game.you") : player.nickname}</span>
                <span className="flex -space-x-1.5 rtl:space-x-reverse">
                  {voters.flatMap((voter) => players.get(voter) ?? []).map((voter) => (
                    <GuestAvatar key={voter.publicId} avatarId={voter.avatarId} nickname={voter.nickname} size={22} decorative className="ring-2 ring-surface" />
                  ))}
                </span>
                <span className="min-w-14 text-end text-[13px] font-extrabold text-muted">{t("game.impostor.voteCount", { count: voters.length })}</span>
              </li>
            );
          })}
        </ul>
      ) : null}
    </div>
  );
}

/** Find the Impostor: role card, one-word clue, talk time with everyone's clues, the vote, then the unmasking. */
export function ImpostorRound({
  snapshot,
  state,
  myId,
  onClue,
  onVote,
  sending,
  error,
}: {
  snapshot: ActivitySnapshot;
  state: ImpostorState;
  myId: string | undefined;
  onClue: (clue: string) => void;
  onVote: (target: string) => void;
  sending: boolean;
  error: string | null;
}) {
  switch (snapshot.phase) {
    case "roles":
      return <RoleCard key={snapshot.round} state={state} />;
    case "clues":
      return <ClueForm key={snapshot.round} state={state} onClue={onClue} sending={sending} error={error} />;
    case "voting":
      return <VoteGrid key={snapshot.round} snapshot={snapshot} state={state} myId={myId} onVote={onVote} sending={sending} />;
    case "revealing":
      return <Unmask snapshot={snapshot} state={state} myId={myId} />;
    default:
      return (
        <div className="flex flex-col">
          {state.myRole ? (
            <div className="px-4 pt-3 md:px-6">
              <CardReminder state={state} />
            </div>
          ) : null}
          <ClueList snapshot={snapshot} state={state} myId={myId} />
        </div>
      );
  }
}
