"use client";

import { useRouter } from "next/navigation";
import { useCallback, useId, useState } from "react";
import { Button } from "@/components/ui/ui.button";
import { Icon } from "@/components/ui/ui.icon";
import { Sheet } from "@/components/ui/ui.sheet";
import { Skeleton } from "@/components/ui/ui.skeleton";
import { StatusDot } from "@/components/ui/ui.status-dot";
import { GuestAvatar } from "@/features/guest/guest.avatar";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import {
  isRoomApiError,
  type CreatedRoom,
  type RoomSummary,
} from "./rooms.api";
import { RoomCard } from "./rooms.card";
import { CreateRoomSheet } from "./rooms.create-sheet";
import { InviteTicket } from "./rooms.invite-ticket";
import { roomPath } from "./rooms.paths";
import {
  useJoinPublicRoom,
  useMyRooms,
  usePublicRooms,
} from "./rooms.use-rooms";

/** An open door with two avatars peeking through: what Hangouts shows when no room is open. */
function EmptyDoorway() {
  return (
    <div aria-hidden="true" className="relative mx-auto h-29.5 w-37.5">
      <span className="absolute bottom-0 inset-s-9.25 h-26 w-19 rounded-t-full border-[3px] border-b-0 border-line-strong bg-elevated" />
      <span className="absolute bottom-0 inset-s-14.5 h-24 w-12.5 origin-left -skew-y-6 rounded-t-[24px] bg-warm-soft" />
      <span className="absolute bottom-1 inset-s-1">
        <GuestAvatar avatarId="owl" size={40} decorative />
      </span>
      <span className="absolute bottom-1 inset-e-1">
        <GuestAvatar avatarId="bunny" size={36} decorative />
      </span>
    </div>
  );
}

function RoomsLoading() {
  const { t } = useInternationalization();
  return (
    <div
      role="status"
      aria-label={t("rooms.loading")}
      className="flex flex-col gap-2.5"
    >
      {[0, 1, 2].map((row) => (
        <div
          key={row}
          className="flex items-center gap-3.5 rounded-card border border-line bg-surface p-3.5"
        >
          <Skeleton className="h-13 w-11.5 rounded-t-full rounded-b-[10px]" />
          <div className="flex flex-1 flex-col gap-2">
            <Skeleton className="h-4 w-2/3" />
            <Skeleton className="h-2 w-1/2" />
            <Skeleton className="h-3 w-1/3" />
          </div>
        </div>
      ))}
    </div>
  );
}

/** Hangouts: rooms you're already in, open public rooms, "Start a room", and the invite ticket after making a private one. */
export function HangoutsScreen() {
  const { t, format } = useInternationalization();
  const router = useRouter();
  const rooms = usePublicRooms();
  const mine = useMyRooms();
  const join = useJoinPublicRoom();
  const [creating, setCreating] = useState(false);
  const [invite, setInvite] = useState<CreatedRoom | null>(null);
  const [joiningId, setJoiningId] = useState<string | null>(null);
  const inviteTitleId = useId();

  const onJoin = useCallback(
    (room: RoomSummary) => {
      setJoiningId(room.publicId);
      join.mutate(room.publicId, {
        onSuccess: () => router.push(roomPath(room.publicId)),
        onError: () => {
          setJoiningId(null);
          void rooms.refetch();
        },
      });
    },
    [join, router, rooms],
  );

  const onOpen = useCallback(
    (room: RoomSummary) => {
      router.push(roomPath(room.publicId));
    },
    [router],
  );

  const onCreated = useCallback(
    (room: CreatedRoom) => {
      setCreating(false);
      if (room.type === "private" && room.invitationToken) setInvite(room);
      else router.push(roomPath(room.publicId));
    },
    [router],
  );

  // Private rooms aren't on the public list, so closing the ticket takes the host into the room.
  const inviteRoomId = invite?.publicId;
  const closeInvite = useCallback(() => {
    setInvite(null);
    if (inviteRoomId) router.push(roomPath(inviteRoomId));
  }, [inviteRoomId, router]);
  const closeCreate = useCallback(() => setCreating(false), []);

  const joinError = join.isError
    ? isRoomApiError(join.error, "full")
      ? t("rooms.joinError.full")
      : isRoomApiError(join.error, "unavailable") ||
          isRoomApiError(join.error, "notFound")
        ? t("rooms.joinError.closed")
        : t("rooms.joinError.generic")
    : null;

  const yours = mine.data ?? [];
  const mineIds = new Set(yours.map((room) => room.publicId));
  const list = (rooms.data ?? []).filter((room) => !mineIds.has(room.publicId));

  return (
    <div className="flex flex-col gap-6">
      <header className="flex flex-col gap-4 md:flex-row md:items-end md:justify-between">
        <div className="flex flex-col gap-1.5">
          <h1 className="text-[30px] font-extrabold leading-[1.15] tracking-tight text-fg md:text-4xl md:tracking-[-0.03em]">
            {t("rooms.title")}
          </h1>
          <p className="max-w-lg text-[15px] leading-normal text-muted md:text-base">
            {t("rooms.description")}
          </p>
        </div>
        <Button
          size="lg"
          onClick={() => setCreating(true)}
          aria-haspopup="dialog"
          className="self-start md:self-auto"
        >
          <Icon name="plus" size={20} strokeWidth={2.2} />
          {t("rooms.start")}
        </Button>
      </header>

      {mine.isError && !mine.data ? (
        <section
          aria-labelledby="your-rooms"
          className="flex flex-col gap-3 md:max-w-2xl"
        >
          <h2
            id="your-rooms"
            className="text-lg font-extrabold tracking-[-0.01em] text-fg"
          >
            {t("rooms.yours")}
          </h2>
          <div className="flex flex-col items-start gap-3 rounded-card border border-line bg-surface p-3.5">
            <p role="alert" className="text-sm font-semibold text-danger-fg">
              {t("rooms.yoursError")}
            </p>
            <Button
              variant="secondary"
              onClick={() => void mine.refetch()}
              loading={mine.isFetching}
            >
              <Icon name="refresh" size={18} strokeWidth={2} />
              {t("rooms.retry")}
            </Button>
          </div>
        </section>
      ) : yours.length > 0 ? (
        <section
          aria-labelledby="your-rooms"
          className="flex flex-col gap-3 md:max-w-2xl"
        >
          <div className="flex min-h-11 items-center justify-between gap-3">
            <h2
              id="your-rooms"
              className="text-lg font-extrabold tracking-[-0.01em] text-fg"
            >
              {t("rooms.yours")}
            </h2>
            <span
              aria-label={t("rooms.yoursCount", { count: yours.length })}
              className="rounded-full bg-elevated px-2.5 py-1 text-[13px] font-extrabold tabular-nums text-muted"
            >
              {format.number(yours.length)}
            </span>
          </div>
          <ul className="flex flex-col gap-2.5">
            {yours.map((room) => (
              <RoomCard
                key={room.publicId}
                room={room}
                onJoin={onOpen}
                joining={false}
                disabled={false}
                open
              />
            ))}
          </ul>
        </section>
      ) : null}

      <section
        aria-labelledby="open-now"
        className="flex flex-col gap-3 md:max-w-2xl"
      >
        <div className="flex min-h-11 items-center justify-between gap-3">
          <h2
            id="open-now"
            className="flex items-center gap-2 text-lg font-extrabold tracking-[-0.01em] text-fg"
          >
            <StatusDot tone="ok" halo pulse />
            {t("rooms.openNow")}
          </h2>
          {rooms.data ? (
            <span
              aria-label={t("rooms.openCount", { count: list.length })}
              className="rounded-full bg-elevated px-2.5 py-1 text-[13px] font-extrabold tabular-nums text-muted"
            >
              {format.number(list.length)}
            </span>
          ) : null}
        </div>

        {joinError ? (
          <p
            role="alert"
            className="rounded-card bg-danger-soft p-3.5 text-sm font-semibold text-danger-fg"
          >
            {joinError}
          </p>
        ) : null}

        {rooms.isPending ? (
          <RoomsLoading />
        ) : rooms.isError && !rooms.data ? (
          <div className="flex flex-col items-center gap-4 rounded-card border border-line bg-surface px-6 py-8 text-center">
            <GuestAvatar avatarId="cloud" size={64} decorative />
            <div role="alert">
              <p className="text-[17px] font-extrabold text-fg">
                {t("rooms.errorTitle")}
              </p>
              <p className="mt-1 text-sm leading-relaxed text-muted">
                {t("rooms.errorDescription")}
              </p>
            </div>
            <Button
              variant="secondary"
              onClick={() => void rooms.refetch()}
              loading={rooms.isFetching}
            >
              <Icon name="refresh" size={18} strokeWidth={2} />
              {t("rooms.retry")}
            </Button>
          </div>
        ) : list.length === 0 ? (
          <div className="flex flex-col items-center gap-4 rounded-card border border-dashed border-line-strong bg-surface px-6 py-8 text-center">
            <EmptyDoorway />
            <div>
              <p className="text-[17px] font-extrabold text-fg">
                {t("rooms.emptyTitle")}
              </p>
              <p className="mt-1 max-w-xs text-sm leading-relaxed text-muted">
                {t("rooms.emptyDescription")}
              </p>
            </div>
            <Button onClick={() => setCreating(true)} aria-haspopup="dialog">
              {t("rooms.start")}
            </Button>
          </div>
        ) : (
          <ul className="flex flex-col gap-2.5">
            {list.map((room) => (
              <RoomCard
                key={room.publicId}
                room={room}
                onJoin={onJoin}
                joining={joiningId === room.publicId && join.isPending}
                disabled={join.isPending}
              />
            ))}
          </ul>
        )}
      </section>

      <CreateRoomSheet
        open={creating}
        onClose={closeCreate}
        onCreated={onCreated}
      />

      <Sheet
        open={invite !== null}
        onClose={closeInvite}
        labelledBy={inviteTitleId}
      >
        {invite?.invitationToken ? (
          <div className="flex flex-col gap-4 pb-4 md:pb-0">
            <div>
              <p className="text-sm font-bold text-ok-fg">
                {t("rooms.invite.eyebrow")}
              </p>
              <h2
                id={inviteTitleId}
                className="mt-0.5 text-xl font-extrabold tracking-[-0.015em] text-fg"
              >
                {t("rooms.invite.title")}
              </h2>
            </div>
            <InviteTicket
              token={invite.invitationToken}
              roomTitle={invite.title}
            />
            <p className="text-[13px] leading-relaxed text-muted">
              {t("rooms.invite.note")}
            </p>
            <Button variant="ghost" size="lg" onClick={closeInvite}>
              {t("rooms.invite.go")}
            </Button>
          </div>
        ) : null}
      </Sheet>
    </div>
  );
}
