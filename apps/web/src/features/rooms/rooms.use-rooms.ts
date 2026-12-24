"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiBaseUrl } from "@/lib/lib.config";
import { closeRoom, createRoom, joinInvitation, joinPublicRoom, leaveRoom, type CreateRoomInput } from "./rooms.api";
import { rememberInvite } from "./rooms.invites";
import { publicRoomsQueryOptions, roomKeys } from "./rooms.queries";

export function usePublicRooms(baseUrl: string = apiBaseUrl) {
  return useQuery(publicRoomsQueryOptions(baseUrl));
}

/** Opens a room. A private room's invite is kept in this tab's memory, since the API only gives it out once. */
export function useCreateRoom(baseUrl: string = apiBaseUrl) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (input: CreateRoomInput) => createRoom(baseUrl, input),
    onSuccess: (room) => {
      if (room.invitationToken) rememberInvite(room.publicId, room.invitationToken);
      if (room.type === "public") void queryClient.invalidateQueries({ queryKey: roomKeys.publicList(baseUrl) });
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
    onSettled: () => void queryClient.invalidateQueries({ queryKey: roomKeys.publicList(baseUrl) }),
  });
}

export function useCloseRoom(baseUrl: string = apiBaseUrl) {
  return useMutation({ mutationFn: (publicId: string) => closeRoom(baseUrl, publicId) });
}
