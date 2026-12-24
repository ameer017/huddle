"use client";

import { useRouter } from "next/navigation";
import { useCallback, useEffect, useRef } from "react";
import { GuestBrand, GuestFrame, GuestTopBar } from "@/features/guest/guest.frame";
import { RestoringScreen } from "@/features/guest/guest.status-screens";
import { useGuestSession } from "@/features/guest/guest.use-session";
import { isRoomApiError } from "./rooms.api";
import { roomPath } from "./rooms.paths";
import { withInvite } from "./rooms.invites";
import { OpeningDoor, RoomMessage } from "./rooms.status-screens";
import { useJoinInvitation } from "./rooms.use-rooms";

/**
 * Opening an invite link. A guest who's ready joins straight away and lands in the room
 * (the address changes, so the invite doesn't stay in the address bar or history).
 * Anyone without a guest yet makes one first; the invite rides along in the address and is used right after.
 */
export function JoinInviteScreen({ token }: { token: string }) {
  const router = useRouter();
  const session = useGuestSession();
  const join = useJoinInvitation();
  const started = useRef(false);
  const guest = session.data;
  const ready = Boolean(guest?.hasCompletedOnboarding && guest.ageAttested);

  const { mutate } = join;
  const attempt = useCallback(() => {
    mutate(token, { onSuccess: (room) => router.replace(roomPath(room.publicId)) });
  }, [mutate, token, router]);

  useEffect(() => {
    if (session.data === undefined) return;
    if (!ready) {
      // Make a guest first; the invite rides along in the address so a refresh on the way keeps it.
      router.replace(withInvite(guest?.ageAttested ? "/welcome" : "/", token));
      return;
    }
    if (started.current) return;
    started.current = true;
    attempt();
  }, [session.data, ready, guest?.ageAttested, token, router, attempt]);

  if (session.data === undefined && !session.isError) return <RestoringScreen />;

  let body;
  if (session.isError || isRoomApiError(join.error, "unreachable")) {
    body = (
      <RoomMessage
        avatarId="cloud"
        title="rooms.invitation.unreachableTitle"
        description="rooms.invitation.unreachableDescription"
        action={{ label: "rooms.room.retry", onClick: () => (session.isError ? void session.refetch() : attempt()), loading: join.isPending || session.isFetching }}
      />
    );
  } else if (isRoomApiError(join.error, "full")) {
    body = <RoomMessage avatarId="owl" title="rooms.room.fullTitle" description="rooms.room.fullDescription" action={{ label: "rooms.room.retry", onClick: attempt, loading: join.isPending }} />;
  } else if (isRoomApiError(join.error, "unavailable")) {
    body = <RoomMessage avatarId="moon" title="rooms.room.closedTitle" description="rooms.room.closedDescription" />;
  } else if (join.isError) {
    body = <RoomMessage avatarId="ghost" title="rooms.invitation.invalidTitle" description="rooms.invitation.invalidDescription" />;
  } else {
    body = <OpeningDoor />;
  }

  return (
    <GuestFrame>
      <GuestTopBar start={<GuestBrand />} />
      {body}
    </GuestFrame>
  );
}
