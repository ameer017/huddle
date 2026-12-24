"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useCallback, useEffect, useRef } from "react";
import { apiBaseUrl } from "@/lib/lib.config";
import { closeRoom, createRoom, joinInvitation, joinPublicRoom, leaveRoom, reissueInvitation, type CreateRoomInput } from "./rooms.api";
import { rememberInvite } from "./rooms.invites";
import { roomPath } from "./rooms.paths";
import { myRoomsQueryOptions, publicRoomsQueryOptions, roomKeys } from "./rooms.queries";

function invalidateRoomLists(queryClient: ReturnType<typeof useQueryClient>, baseUrl: string) {
  void queryClient.invalidateQueries({ queryKey: roomKeys.publicList(baseUrl) });
  void queryClient.invalidateQueries({ queryKey: roomKeys.mine(baseUrl) });
}

export function usePublicRooms(baseUrl: string = apiBaseUrl) {
  return useQuery(publicRoomsQueryOptions(baseUrl));
}

export function useMyRooms(baseUrl: string = apiBaseUrl) {
  return useQuery(myRoomsQueryOptions(baseUrl));
}

/** Opens a room. A private room's invite is kept in this tab's memory until the host reissues it or the tab is closed. */
export function useCreateRoom(baseUrl: string = apiBaseUrl) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (input: CreateRoomInput) => createRoom(baseUrl, input),
    onSuccess: (room) => {
      if (room.invitationToken) rememberInvite(room.publicId, room.invitationToken);
      invalidateRoomLists(queryClient, baseUrl);
    },
  });
}

/** Host-only: mint a new private invite and keep it in this tab's memory. */
export function useReissueInvitation(baseUrl: string = apiBaseUrl) {
  return useMutation({
    mutationFn: (publicId: string) => reissueInvitation(baseUrl, publicId),
    onSuccess: (room) => {
      if (room.invitationToken) rememberInvite(room.publicId, room.invitationToken);
    },
  });
}

export function useJoinPublicRoom(baseUrl: string = apiBaseUrl) {
  return useMutation({ mutationFn: (publicId: string) => joinPublicRoom(baseUrl, publicId) });
}

export function useJoinInvitation(baseUrl: string = apiBaseUrl) {
  return useMutation({ mutationFn: (token: string) => joinInvitation(baseUrl, token) });
}

export function useLeaveRoom(baseUrl: string = apiBaseUrl) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (publicId: string) => leaveRoom(baseUrl, publicId),
    onSettled: () => invalidateRoomLists(queryClient, baseUrl),
  });
}

export function useCloseRoom(baseUrl: string = apiBaseUrl) {
  return useMutation({ mutationFn: (publicId: string) => closeRoom(baseUrl, publicId) });
}

/**
 * Leaving the room screen any way inside the app (Back, the sidebar, the browser's back button) gives the seat back.
 * `skip` says when there's nothing to leave (the room closed, or it couldn't be opened).
 * Returns a function to call when the screen has already left (the Leave button), so it isn't sent twice.
 * Closing the tab can't be caught reliably (a reload looks the same), so the API has to clear those seats.
 */
export function useLeaveOnExit(publicId: string, skip: boolean, baseUrl: string = apiBaseUrl): () => void {
  const queryClient = useQueryClient();
  const done = useRef(false);
  const skipRef = useRef(skip);
  useEffect(() => {
    skipRef.current = skip;
  }, [skip]);

  useEffect(() => {
    done.current = false;
    const path = roomPath(publicId);
    return () => {
      // Wait a tick: a remount of the same room (React's dev double run, or the same address) isn't leaving.
      setTimeout(() => {
        if (done.current || skipRef.current || window.location.pathname === path) return;
        done.current = true;
        void leaveRoom(baseUrl, publicId)
          .catch(() => undefined)
          .finally(() => invalidateRoomLists(queryClient, baseUrl));
      }, 0);
    };
  }, [publicId, baseUrl, queryClient]);

  return useCallback(() => {
    done.current = true;
  }, []);
}
