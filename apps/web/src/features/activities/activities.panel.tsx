"use client";

import { useState } from "react";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import type { MessageKey, Translate } from "@/internationalization/internationalization.translate";
import type { RoomType } from "@/features/rooms/rooms.api";
import type { RoomConnectionFactory } from "@/features/rooms/rooms.hub";
import { isActivityApiError, type ActivityErrorKind, type ActivitySnapshot } from "./activities.api";
import { activityById, type ActivityId } from "./activities.catalog";
import { ImpostorRound } from "./activities.impostor";
import { GameInvite, PickSheet, ReadyPanel } from "./activities.lobby";
import { ResultsPanel, StoppedPanel } from "./activities.results";
import { GameStrip } from "./activities.shell";
import { TriviaRound } from "./activities.trivia";
import { useNow, useRoomActivity } from "./activities.use-activity";
import { activityMode, canStart as canStartIn, type ActivityMode } from "./activities.view";
import { WouldYouRatherRound } from "./activities.would-you-rather";

const errorKeys: Partial<Record<ActivityErrorKind, MessageKey>> = {
  notEnough: "game.errors.notEnough",
  started: "game.errors.started",
  closed: "game.errors.closed",
  alreadySent: "game.errors.alreadySent",
  clueLength: "game.errors.clueLength",
  clueOneWord: "game.errors.clueOneWord",
  selfVote: "game.errors.selfVote",
  forbidden: "game.errors.forbidden",
  rateLimited: "game.errors.rateLimited",
  unreachable: "game.errors.unreachable",
};

export function activityErrorText(error: unknown, t: Translate): string | null {
  if (!error) return null;
  const key = isActivityApiError(error) ? errorKeys[error.kind] : undefined;
  return t(key ?? "game.errors.generic");
}

/**
 * How much room the game takes:
 * - strip: a slim card above the chat (no game on)
 * - full: the game is the main thing, chat shrinks to a few lines
 * - talk: talk time, chat is the main thing and the game shows the result above it
 * - none: nothing to show yet
 */
export type ActivityLayout = "none" | "strip" | "full" | "talk";

export type RoomGame = ReturnType<typeof useRoomGame>;

/**
 * Everything the room needs about its game: the server's snapshot, what to show, and how much space it takes.
 * "Back to chatting" after a game is remembered for that game only.
 */
export function useRoomGame({
  publicId,
  roomType,
  isHost,
  connect,
}: {
  publicId: string;
  roomType: RoomType;
  isHost: boolean;
  connect?: RoomConnectionFactory;
}) {
  const live = useRoomActivity(publicId, { connect });
  const { snapshot } = live;
  const [dismissed, setDismissed] = useState<string | null>(null);
  const [picking, setPicking] = useState(false);
  const mode: ActivityMode = activityMode(snapshot, { isHost });
  const endedKey = snapshot && (mode === "results" || mode === "stopped") ? `${snapshot.activity}:${snapshot.status}:${snapshot.round}:${snapshot.players.length}` : null;
  const closed = endedKey !== null && dismissed === endedKey;
  const host = canStartIn(roomType, isHost);

  let layout: ActivityLayout;
  if (live.query.isPending || (live.query.isError && !snapshot)) layout = "none";
  else if (!snapshot) layout = roomType === "matched" ? "none" : "strip";
  else if (closed) layout = "strip";
  else if (mode === "talk") layout = "talk";
  else layout = "full";

  return {
    ...live,
    mode,
    layout,
    canStart: host,
    picking,
    openPicker: () => setPicking(true),
    closePicker: () => setPicking(false),
    backToChat: () => setDismissed(endedKey),
    reopen: () => setDismissed(null),
  };
}

/** The slim card shown above the chat when no game is on. */
export function GameInviteBar({ game, roomType }: { game: RoomGame; roomType: RoomType }) {
  const { t } = useInternationalization();
  const { snapshot } = game;
  if (!snapshot) {
    if (roomType === "matched") return null;
    return game.canStart ? (
      <GameInvite title={t("game.pick.strip")} body={t("game.pick.stripBody")} action={t("game.pick.open")} onAction={game.openPicker} />
    ) : (
      <GameInvite title={t("game.waitHost.title")} body={t("game.waitHost.body")} />
    );
  }
  const name = t(activityById(snapshot.activity).title);
  return game.canStart ? (
    <GameInvite title={t("game.again.title", { game: name })} body={t("game.again.body")} action={t("game.results.again")} onAction={game.reopen} />
  ) : (
    <GameInvite title={t("game.again.title", { game: name })} body={t("game.ready.waitHost")} />
  );
}

/** The host's game picker, for rooms that haven't played yet. */
export function GamePickSheet({ game, present }: { game: RoomGame; present: number }) {
  const { t } = useInternationalization();
  return (
    <PickSheet
      open={game.picking}
      onClose={game.closePicker}
      present={present}
      starting={game.start.isPending}
      error={activityErrorText(game.start.error, t)}
      onStart={(input) => game.start.mutate(input, { onSuccess: game.closePicker })}
    />
  );
}

/** The game itself: ready, each phase of each game, results, or the early stop. */
export function GameStage({ game, myId, members, myAvatarId }: { game: RoomGame; myId: string | undefined; members: { publicId: string; nickname: string; avatarId: string }[]; myAvatarId: string | null | undefined }) {
  const { t } = useInternationalization();
  const { snapshot, mode } = game;
  const now = useNow(Boolean(snapshot?.endsAt));
  if (!snapshot) return null;
  const startError = activityErrorText(game.start.error, t);
  const sendError = activityErrorText(game.submit.error, t);
  const again = () => game.start.mutate({ activity: snapshot.activity as ActivityId }, { onSuccess: game.reopen });

  if (mode === "ready") {
    const seats = snapshot.players.length > 0 ? snapshot.players : members;
    return <ReadyPanel activity={snapshot.activity} seats={seats} canStart={game.canStart} starting={game.start.isPending} error={startError} onStart={() => game.start.mutate({})} />;
  }
  if (mode === "results") {
    return <ResultsPanel snapshot={snapshot} myId={myId} canStart={game.canStart} starting={game.start.isPending} error={startError} onAgain={again} onClose={game.backToChat} />;
  }
  if (mode === "stopped") {
    return <StoppedPanel avatarId={myAvatarId} canStart={game.canStart} starting={game.start.isPending} error={startError} onAgain={again} onClose={game.backToChat} />;
  }

  const talk = mode === "talk";
  const sending = game.submit.isPending;
  const { state } = snapshot;
  return (
    <section aria-label={t("game.region")} className="flex min-h-0 flex-1 flex-col">
      <GameStrip snapshot={snapshot} now={now} myId={myId} />
      {sendError && !talk ? (
        <p role="alert" className="mx-4 mt-2 rounded-[var(--radius-control)] bg-danger-soft px-3 py-2 text-[13px] font-semibold text-danger-fg md:mx-6">
          {sendError}
        </p>
      ) : null}
      <div className="flex min-h-0 flex-1 flex-col overflow-y-auto">
        {state.game === "would-you-rather" ? (
          <WouldYouRatherRound snapshot={snapshot} state={state} onVote={(vote) => game.submit.mutate({ vote })} sending={sending} compact={talk} />
        ) : state.game === "trivia" ? (
          <TriviaRound snapshot={snapshot} state={state} myId={myId} onAnswer={(optionIndex) => game.submit.mutate({ optionIndex })} sending={sending} compact={talk} />
        ) : (
          <ImpostorRound
            snapshot={snapshot}
            state={state}
            myId={myId}
            onClue={(clue) => game.submit.mutate({ clue })}
            onVote={(targetPublicId) => game.submit.mutate({ targetPublicId })}
            sending={sending}
            error={null}
          />
        )}
      </div>
    </section>
  );
}

/** The heading over the chat during talk time, with when the next part starts. */
export function TalkHeader({ snapshot }: { snapshot: ActivitySnapshot }) {
  const { t } = useInternationalization();
  const now = useNow(Boolean(snapshot.endsAt));
  const left = snapshot.endsAt ? Math.max(0, Math.ceil((Date.parse(snapshot.endsAt) - now) / 1000)) : 0;
  const time = `0:${String(left).padStart(2, "0")}`;
  const impostor = snapshot.activity === "impostor";
  const lastRound = snapshot.round >= activityById(snapshot.activity).rounds;
  return (
    <div className="flex items-center justify-between gap-2.5 px-4 pt-2.5 md:px-6">
      <span className="text-[15px] font-extrabold text-fg">{t(impostor ? "game.talk.impostor" : "game.talk.title")}</span>
      <span className="inline-flex h-7 items-center rounded-full bg-accent-soft px-2.5 text-[12px] font-extrabold tabular-nums text-accent">
        {t(impostor ? "game.talk.vote" : lastRound ? "game.talk.last" : "game.talk.next", { time })}
      </span>
    </div>
  );
}
