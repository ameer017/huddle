import { queryOptions } from "@tanstack/react-query";
import { isRoomApiError, listPublicRooms } from "./rooms.api";

export const roomKeys = {
  all: ["rooms"] as const,
  publicList: (baseUrl: string) => [...roomKeys.all, "public", baseUrl] as const,
  /** The live room: filled from the chat connection, never fetched over HTTP. */
  live: (baseUrl: string, publicId: string) => [...roomKeys.all, "live", baseUrl, publicId] as const,
};

/** Open public rooms for Hangouts. Checked again every 30 seconds while the page is open. */
export function publicRoomsQueryOptions(baseUrl: string) {
  return queryOptions({
    queryKey: roomKeys.publicList(baseUrl),
    queryFn: ({ signal }) => listPublicRooms(baseUrl, { signal }),
    staleTime: 15_000,
    refetchInterval: 30_000,
    retry: (failureCount, error) => failureCount < 1 && isRoomApiError(error, "unreachable"),
  });
}
