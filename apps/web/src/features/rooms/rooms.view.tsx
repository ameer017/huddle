"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { Icon } from "@/components/ui/ui.icon";
import {
  GameInviteBar,
  GamePickSheet,
  GameStage,
  TalkHeader,
  useRoomGame,
} from "@/features/activities/activities.panel";
import { StatusDot } from "@/components/ui/ui.status-dot";
import { GuestAvatar } from "@/features/guest/guest.avatar";
import {
  PersonSheet,
  type SafetyNotice,
} from "@/features/safety/safety.person-sheet";
import { useGuestSession } from "@/features/guest/guest.use-session";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import type { MessageKey } from "@/internationalization/internationalization.translate";
import { cx } from "@/lib/lib.cx";
import type { RoomErrorKind, RoomParticipant } from "./rooms.api";
import { RoomComposer } from "./rooms.composer";
import { DoorTile } from "./rooms.door";
import { RoomFeed } from "./rooms.feed";
import type { LiveRoom } from "./rooms.live-state";
import { InfoSheet, PeopleList, PeopleSheet } from "./rooms.sheets";
import { OpeningDoor, RoomMessage } from "./rooms.status-screens";
import { SeatDots } from "./rooms.seats";
import type { RoomConnectionFactory } from "./rooms.hub";
import { useLiveRoom, type LiveRoomStatus } from "./rooms.use-live-room";
import { useLeaveOnExit, useLeaveRoom } from "./rooms.use-rooms";

const icebreakers = [
  "rooms.room.ice1",
  "rooms.room.ice2",
  "rooms.room.ice3",
  "rooms.room.ice4",
] as const satisfies readonly MessageKey[];

/** The first one in: a little table with empty seats, a wave, and icebreakers to send with one tap. */
function EmptyTable({
  avatarId,
  onPick,
}: {
  avatarId: string | null | undefined;
  onPick: ((text: string) => void) | null;
}) {
  const { t } = useInternationalization();
  return (
    <div className="flex flex-1 flex-col items-center justify-center gap-5 px-6 py-8 text-center">
      <div aria-hidden="true" className="relative h-[120px] w-[200px]">
        <span className="absolute inset-x-6 bottom-6 h-10 rounded-[50%] bg-sand-soft" />
        {[
          "start-1 top-8",
          "end-1 top-8",
          "start-9 bottom-0",
          "end-9 bottom-0",
        ].map((spot) => (
          <span
            key={spot}
            className={cx(
              "absolute size-9 rounded-full border-2 border-dashed border-line-strong",
              spot,
            )}
          />
        ))}
        <span className="absolute start-1/2 top-0 -translate-x-1/2 rtl:translate-x-1/2">
          <GuestAvatar avatarId={avatarId} size={64} decorative />
          <span className="animate-wave absolute -end-3 top-1 text-[22px]">
            <svg
              width="22"
              height="22"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              strokeWidth="2"
              strokeLinecap="round"
              strokeLinejoin="round"
              className="text-warm-icon"
            >
              <path d="M7 11V6a1.5 1.5 0 0 1 3 0v5M10 10V4.5a1.5 1.5 0 0 1 3 0V10M13 10V5.5a1.5 1.5 0 0 1 3 0V12M16 11.5a1.5 1.5 0 0 1 3 0V15a6 6 0 0 1-6 6h-1a6 6 0 0 1-5-2.7L4.3 14.6a1.5 1.5 0 0 1 2.4-1.8L8 14.5" />
            </svg>
          </span>
        </span>
      </div>
      <div>
        <p className="text-xl font-extrabold tracking-[-0.015em] text-fg">
          {t("rooms.room.emptyTitle")}
        </p>
        {onPick ? (
          <p className="mt-1 max-w-xs text-sm leading-relaxed text-muted">
            {t("rooms.room.emptyDescription")}
          </p>
        ) : null}
      </div>
      {onPick ? (
        <div
          role="group"
          aria-label={t("rooms.room.icebreakers")}
          className="flex max-w-sm flex-wrap justify-center gap-2"
        >
          {icebreakers.map((key) => (
            <button
              key={key}
              type="button"
              onClick={() => onPick(t(key))}
              className="rounded-full border border-line bg-surface px-3.5 py-2 text-sm font-bold text-fg transition-[border-color,transform] hover:border-accent active:scale-95"
            >
              {t(key)}
            </button>
          ))}
        </div>
      ) : null}
    </div>
  );
}

/** Reconnecting (amber, sending paused) or lost (red, with Try again). */
function ConnectionBar({
  status,
  onRetry,
}: {
  status: LiveRoomStatus;
  onRetry: () => void;
}) {
  const { t } = useInternationalization();
  if (status === "reconnecting") {
    return (
      <div
        role="status"
        className="flex items-center gap-2.5 bg-warn-soft px-4 py-2.5 text-sm font-semibold text-warn-fg md:px-6"
      >
        <span
          aria-hidden="true"
          className="size-3.5 animate-spin rounded-full border-2 border-current border-t-transparent motion-reduce:animate-none"
        />
        {t("rooms.room.reconnecting")}
      </div>
    );
  }
  if (status === "offline") {
    return (
      <div
        role="alert"
        className="flex items-center gap-2.5 bg-danger-soft px-4 py-2 text-sm font-semibold text-danger-fg md:px-6"
      >
        <StatusDot tone="danger" />
        <span className="flex-1">{t("rooms.room.offline")}</span>
        <button
          type="button"
          onClick={onRetry}
          className="min-h-9 rounded-full bg-surface px-3 text-[13px] font-extrabold text-fg"
        >
          {t("rooms.room.retry")}
        </button>
      </div>
    );
  }
  return null;
}

/** After mute, block, remove or a report: a short note under the header that goes away on its own. */
function NoticeBar({
  notice,
  onDismiss,
}: {
  notice: SafetyNotice | null;
  onDismiss: () => void;
}) {
  const { t } = useInternationalization();
  useEffect(() => {
    if (!notice) return;
    const timer = setTimeout(onDismiss, 8_000);
    return () => clearTimeout(timer);
  }, [notice, onDismiss]);
  if (!notice) return null;
  return (
    <div
      role="status"
      className="flex items-start gap-2.5 border-b border-line bg-elevated px-4 py-2.5 text-sm font-semibold leading-snug text-fg md:px-6"
    >
      <Icon
        name="check"
        size={18}
        strokeWidth={2.4}
        className="mt-px shrink-0 text-ok-fg"
      />
      <span className="flex-1">{t(notice.key, { name: notice.name })}</span>
      <button
        type="button"
        onClick={onDismiss}
        aria-label={t("safety.dismiss")}
        className="-my-1 grid size-8 shrink-0 place-items-center rounded-lg text-muted hover:bg-bg"
      >
        <Icon name="close" size={16} strokeWidth={2.4} />
      </button>
    </div>
  );
}

/** In place of the message box once the host has muted this guest. */
function MutedBar() {
  const { t } = useInternationalization();
  return (
    <div
      role="status"
      className="flex items-center gap-3 border-t border-line bg-bg px-4 pt-3 pb-safe md:px-6 md:pb-4"
    >
      <span
        aria-hidden="true"
        className="grid size-11 shrink-0 place-items-center rounded-full bg-warn-soft text-warn-fg"
      >
        <Icon name="micOff" size={20} strokeWidth={2.2} />
      </span>
      <span className="flex flex-col gap-0.5">
        <strong className="text-[15px] font-extrabold text-fg">
          {t("safety.mutedTitle")}
        </strong>
        <span className="text-[13px] font-semibold leading-snug text-muted">
          {t("safety.mutedBody")}
        </span>
      </span>
    </div>
  );
}

function RoomHeader({
  room,
  onInfo,
  onPeople,
  onLeave,
  leaving,
}: {
  room: LiveRoom;
  onInfo: () => void;
  onPeople: () => void;
  onLeave: () => void;
  leaving: boolean;
}) {
  const { t } = useInternationalization();
  const { room: summary, presence } = room;
  const shown = presence.slice(0, 3);
  const extra = presence.length - shown.length;
  return (
    <header className="flex items-center gap-1.5 border-b border-line bg-bg ps-1.5 pe-3 pt-[max(env(safe-area-inset-top),8px)] pb-2 md:px-5 md:py-3">
      <Link
        href="/rooms"
        aria-label={t("rooms.room.back")}
        className="grid size-11 shrink-0 place-items-center rounded-full text-fg hover:bg-elevated md:hidden"
      >
        <Icon
          name="back"
          size={22}
          strokeWidth={2.2}
          className="rtl:-scale-x-100"
        />
      </Link>
      <button
        type="button"
        onClick={onInfo}
        aria-haspopup="dialog"
        aria-label={t("rooms.room.details")}
        className="flex min-w-0 flex-1 items-center gap-2.5 rounded-[var(--radius-control)] py-1 pe-2 text-start hover:bg-elevated md:ps-1"
      >
        <DoorTile publicId={summary.publicId} title={summary.title} size={34} />
        <span className="min-w-0">
          <span className="block truncate text-base font-extrabold text-fg">
            {summary.title}
          </span>
          <span className="flex items-center gap-1.5 whitespace-nowrap text-[12px] font-semibold text-muted">
            {summary.type === "private" ? (
              <Icon name="lock" size={12} strokeWidth={2.4} />
            ) : null}
            {t(
              summary.type === "private"
                ? "rooms.private"
                : summary.type === "matched"
                  ? "rooms.matched"
                  : "rooms.public",
            )}
            <span aria-hidden="true">{"·"}</span>
            <StatusDot tone="ok" size="sm" pulse />
            {t("rooms.room.hereNow", { count: presence.length })}
          </span>
        </span>
      </button>
      <button
        type="button"
        onClick={onPeople}
        aria-haspopup="dialog"
        aria-label={t("rooms.room.who")}
        className="flex h-11 items-center rounded-full px-1.5 hover:bg-elevated lg:hidden"
      >
        <span className="flex -space-x-2 rtl:space-x-reverse">
          {shown.map((person) => (
            <GuestAvatar
              key={person.publicId}
              avatarId={person.avatarId}
              nickname={person.nickname}
              size={28}
              decorative
              className="ring-2 ring-bg"
            />
          ))}
        </span>
        {extra > 0 ? (
          <span className="ms-1 text-[12px] font-extrabold text-muted">{`+${extra}`}</span>
        ) : null}
      </button>
      <button
        type="button"
        onClick={onLeave}
        disabled={leaving}
        className="ms-1 h-10 shrink-0 rounded-full border border-line px-3.5 text-sm font-extrabold text-danger-fg hover:border-danger/50 hover:bg-danger-soft disabled:opacity-60"
      >
        <span className="md:hidden">
          {t(leaving ? "rooms.room.leaving" : "rooms.room.leave")}
        </span>
        <span className="hidden md:inline">
          {t(leaving ? "rooms.room.leaving" : "rooms.room.leaveRoom")}
        </span>
      </button>
    </header>
  );
}

const failures: Partial<
  Record<
    RoomErrorKind,
    {
      title: MessageKey;
      description: MessageKey;
      avatar: "ghost" | "owl" | "cloud";
    }
  >
> = {
  notFound: {
    title: "rooms.room.notFoundTitle",
    description: "rooms.room.notFoundDescription",
    avatar: "ghost",
  },
  forbidden: {
    title: "rooms.room.notFoundTitle",
    description: "rooms.room.notFoundDescription",
    avatar: "ghost",
  },
  full: {
    title: "rooms.room.fullTitle",
    description: "rooms.room.fullDescription",
    avatar: "owl",
  },
  banned: {
    title: "safety.bannedTitle",
    description: "safety.bannedDescription",
    avatar: "ghost",
  },
};

/** A live room: the conversation, who's here, typing, and getting back in after a dropped connection. */
export function RoomScreen({
  publicId,
  connect,
  connectActivity,
}: {
  publicId: string;
  /** Tests pass fake connections. */
  connect?: RoomConnectionFactory;
  connectActivity?: RoomConnectionFactory;
}) {
  const router = useRouter();
  const { t } = useInternationalization();
  const { data: guest } = useGuestSession();
  const live = useLiveRoom(publicId, { connect });
  const leave = useLeaveRoom();
  const [sheet, setSheet] = useState<"people" | "info" | null>(null);
  const [person, setPerson] = useState<RoomParticipant | null>(null);
  const [notice, setNotice] = useState<SafetyNotice | null>(null);
  const [draft, setDraft] = useState("");
  const myId = guest?.publicId;

  const {
    room,
    status,
    failure,
    retry,
    send,
    typing,
    stopTyping,
    mutedByHost,
  } = live;
  const isHost =
    room?.participants.some(
      (person) => person.publicId === myId && person.role === "host",
    ) ?? false;
  const game = useRoomGame({
    publicId,
    roomType: room?.room.type ?? "public",
    isHost,
    connect: connectActivity,
  });
  const markLeft = useLeaveOnExit(
    publicId,
    status === "closed" || status === "failed" || status === "removed",
  );

  const closeSheet = useCallback(() => setSheet(null), []);
  const dismissNotice = useCallback(() => setNotice(null), []);
  const pickPerson = useCallback((picked: RoomParticipant) => {
    setSheet(null);
    setPerson(picked);
  }, []);
  const onLeave = useCallback(() => {
    // Head back straight away; the leave request finishes in the background (the API answers either way).
    markLeft();
    leave.mutate(publicId);
    router.push("/rooms");
  }, [leave, publicId, router, markLeft]);

  if (status === "removed") {
    return (
      <RoomMessage
        avatarId="ghost"
        title="safety.removedTitle"
        description="safety.removedDescription"
      />
    );
  }
  if (status === "closed") {
    return (
      <RoomMessage
        avatarId="moon"
        title="rooms.room.closedTitle"
        description="rooms.room.closedDescription"
      />
    );
  }
  if (status === "failed") {
    const known = failure ? failures[failure] : undefined;
    if (known) {
      return (
        <RoomMessage
          avatarId={known.avatar}
          title={known.title}
          description={known.description}
          action={
            failure === "full"
              ? { label: "rooms.room.retry", onClick: retry }
              : undefined
          }
        />
      );
    }
    return (
      <RoomMessage
        avatarId="cloud"
        title="rooms.room.errorTitle"
        description="rooms.room.errorDescription"
        action={{ label: "rooms.room.retry", onClick: retry }}
      />
    );
  }
  if (!room) {
    if (status === "offline") {
      return (
        <RoomMessage
          avatarId="cloud"
          title="rooms.room.errorTitle"
          description="rooms.room.errorDescription"
          action={{ label: "rooms.room.retry", onClick: retry }}
        />
      );
    }
    return <OpeningDoor />;
  }

  const empty =
    room.messages.length === 0 &&
    room.presence.every((person) => person.publicId === myId);
  const paused = status !== "live";

  const gameOn = game.layout === "full" || game.layout === "talk";
  // During Trivia answering, chat stays visible but sending waits for the reveal, so nobody gives the answer away.
  const answering =
    game.snapshot?.activity === "trivia" &&
    game.snapshot.phase === "answering" &&
    game.layout === "full";
  const composer = mutedByHost ? (
    <MutedBar />
  ) : (
    <RoomComposer
      paused={paused}
      heldNote={answering ? t("game.trivia.chatHeld") : null}
      onSend={send}
      onTyping={typing}
      onStopTyping={stopTyping}
      draft={draft}
      onDraftChange={setDraft}
    />
  );
  const canHost = isHost && room.room.type !== "matched";

  return (
    <div className="flex h-dvh min-h-0 flex-1">
      <div className="flex min-w-0 flex-1 flex-col">
        <RoomHeader
          room={room}
          onInfo={() => setSheet("info")}
          onPeople={() => setSheet("people")}
          onLeave={onLeave}
          leaving={leave.isPending}
        />
        <ConnectionBar status={status} onRetry={retry} />
        <NoticeBar notice={notice} onDismiss={dismissNotice} />
        {game.layout === "strip" ? (
          <GameInviteBar game={game} roomType={room.room.type} />
        ) : null}
        {gameOn ? (
          <div className="flex min-h-0 flex-1 flex-col lg:flex-row">
            <div
              className={cx(
                "flex min-h-0 flex-col lg:max-h-none lg:flex-1",
                game.layout === "full" ? "flex-1" : "max-h-[46%] shrink-0",
              )}
            >
              <GameStage
                game={game}
                myId={myId}
                members={room.participants}
                myAvatarId={guest?.avatarId}
              />
            </div>
            <div
              className={cx(
                "flex min-h-0 flex-col border-t border-line bg-bg lg:h-auto lg:w-80 lg:shrink-0 xl:w-100 lg:border-s lg:border-t-0",
                game.layout === "full" ? "h-38 shrink-0" : "flex-1",
              )}
            >
              {game.layout === "talk" && game.snapshot ? (
                <TalkHeader snapshot={game.snapshot} />
              ) : null}
              <div className="flex min-h-0 flex-1 flex-col overflow-y-auto">
                <RoomFeed room={room} myId={myId} />
              </div>
              {composer}
            </div>
          </div>
        ) : (
          <>
            <div className="flex min-h-0 flex-1 flex-col overflow-y-auto">
              {empty ? (
                <EmptyTable
                  avatarId={guest?.avatarId}
                  onPick={mutedByHost ? null : setDraft}
                />
              ) : (
                <RoomFeed room={room} myId={myId} />
              )}
            </div>
            {composer}
          </>
        )}
      </div>

      {gameOn ? null : (
        <aside
          aria-labelledby="room-people"
          className="hidden w-80 shrink-0 flex-col gap-3 overflow-y-auto border-s border-line bg-bg px-5 py-5 lg:flex"
        >
          <h2 id="room-people" className="text-lg font-extrabold text-fg">
            {/* Shares the sheet's heading */}
            <PeopleHeading room={room} />
          </h2>
          <SeatDots
            occupancy={room.room.occupancy}
            capacity={room.room.capacity}
          />
          {room.participants.length > 1 ? (
            <p className="-mt-1 text-[13px] font-semibold text-muted">
              {t("safety.tapHint")}
            </p>
          ) : null}
          <PeopleList room={room} myId={myId} onPick={pickPerson} />
        </aside>
      )}

      <GamePickSheet game={game} present={room.participants.length} />
      <PeopleSheet
        open={sheet === "people"}
        onClose={closeSheet}
        room={room}
        myId={myId}
        onPick={pickPerson}
      />
      <PersonSheet
        person={person}
        roomPublicId={publicId}
        roomTitle={room.room.title}
        isHost={canHost}
        present={
          person
            ? room.presence.some((guest) => guest.publicId === person.publicId)
            : false
        }
        onClose={() => setPerson(null)}
        onDone={setNotice}
      />
      <InfoSheet
        open={sheet === "info"}
        onClose={closeSheet}
        room={room}
        isHost={isHost}
        onClosed={() => router.push("/rooms")}
      />
    </div>
  );
}

function PeopleHeading({ room }: { room: LiveRoom }) {
  const { t } = useInternationalization();
  return (
    <>
      {t("rooms.room.who")}
      <span className="ms-2 text-sm font-semibold text-muted">
        {t("rooms.seatsTaken", {
          count: room.room.occupancy,
          capacity: room.room.capacity,
        })}
      </span>
    </>
  );
}
