"use client";

import { useMutation, useQueryClient } from "@tanstack/react-query";
import type { LiveRoom } from "@/features/rooms/rooms.live-state";
import { roomKeys } from "@/features/rooms/rooms.queries";
import { apiBaseUrl } from "@/lib/lib.config";
import { blockGuest, hostMuteGuest, muteGuest, removeGuest, reportGuest, type ReportReason } from "./safety.api";
import { hideGuest, removeFromRoom } from "./safety.live-state";

export type ModerationAction = "block" | "mute" | "remove" | "hostMute";

export type ReportVariables = { reason: ReportReason; details: string; alsoBlock: boolean };

/** A note is required when the reason is "other": the API turns those down without one. */
export function needsNote(reason: ReportReason | null, details: string): boolean {
  return reason === "other" && details.trim().length === 0;
}

/**
 * Report, block and mute for anyone in the room; remove and mute-for-everyone for the host.
 * Each one updates the live room straight away, the same way the API's next snapshot will look.
 */
export function useModeration(roomPublicId: string, guestPublicId: string | null, baseUrl: string = apiBaseUrl) {
  const queryClient = useQueryClient();
  const change = (fn: (room: LiveRoom, id: string) => LiveRoom) => {
    if (!guestPublicId) return;
    queryClient.setQueryData<LiveRoom>(roomKeys.live(baseUrl, roomPublicId), (current) => (current ? fn(current, guestPublicId) : current));
  };
  const target = () => {
    if (!guestPublicId) throw new Error("No one is picked.");
    return { guestPublicId, roomPublicId };
  };

  const act = useMutation({
    mutationFn: async (action: ModerationAction) => {
      const who = target();
      if (action === "block") return blockGuest(baseUrl, who);
      if (action === "mute") return muteGuest(baseUrl, who);
      if (action === "remove") return removeGuest(baseUrl, who);
      return hostMuteGuest(baseUrl, who);
    },
    onSuccess: (_result, action) => {
      if (action === "block" || action === "mute") change(hideGuest);
      if (action === "remove") change(removeFromRoom);
    },
  });

  const report = useMutation({
    mutationFn: async ({ reason, details, alsoBlock }: ReportVariables) => {
      const who = target();
      await reportGuest(baseUrl, { ...who, reason, details });
      // The report has landed, so a failed block after it can't make the report look failed. It comes back as blockFailed instead,
      // so the sheet can say the block didn't go through and offer it again.
      if (alsoBlock) {
        try {
          await blockGuest(baseUrl, who);
          return { blocked: true, blockFailed: false };
        } catch {
          return { blocked: false, blockFailed: true };
        }
      }
      return { blocked: false, blockFailed: false };
    },
    onSuccess: ({ blocked }) => {
      if (blocked) change(hideGuest);
    },
  });

  return { act, report };
}
