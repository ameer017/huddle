"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { getCsrfToken, resetCsrfToken } from "@/features/guest/guest.api";
import { guestKeys } from "@/features/guest/guest.queries";
import { isStaleTokenError } from "@/features/rooms/rooms.hub";
import type { ActivityId } from "@/features/activities/activities.catalog";
import { apiBaseUrl } from "@/lib/lib.config";
import {
  declineMatch,
  leaveQueue,
  parseMatchTicket,
  QUEUE_TTL_MS,
  startCustomMatch,
  startQuickMatch,
  type CustomMatchInput,
  type MatchTicket,
} from "./matchmaking.api";
import { createLobbyConnection, type LobbyConnection, type LobbyConnectionFactory } from "./matchmaking.hub";
import { currentTicketQueryOptions, matchKeys, settleTicket } from "./matchmaking.queries";

export type MatchRequest = { mode: "quick"; activity: ActivityId } | ({ mode: "custom" } & CustomMatchInput);

/** The same search again, from a ticket that ended. */
export function requestFrom(ticket: MatchTicket): MatchRequest {
  if (ticket.mode === "custom" && ticket.preferredGroupSize !== null && ticket.language !== null) {
    return { mode: "custom", activity: ticket.activity, groupSize: ticket.preferredGroupSize, language: ticket.language };
  }
  return { mode: "quick", activity: ticket.activity };
}

/** When the search started: the API only gives its end. */
export function searchStartedAt(ticket: MatchTicket): number {
  return Date.parse(ticket.expiresAt) - QUEUE_TTL_MS;
}

export function useStartMatch(baseUrl: string = apiBaseUrl) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: MatchRequest) =>
      request.mode === "quick"
        ? startQuickMatch(baseUrl, request.activity)
        : startCustomMatch(baseUrl, { activity: request.activity, groupSize: request.groupSize, language: request.language }),
    onSuccess: (ticket) => queryClient.setQueryData(matchKeys.current(baseUrl), ticket),
  });
}

export function useLeaveQueue(baseUrl: string = apiBaseUrl) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => leaveQueue(baseUrl),
    onSuccess: () => queryClient.setQueryData(matchKeys.current(baseUrl), null),
    // A match formed in the meantime: show it.
    onError: () => void queryClient.invalidateQueries({ queryKey: matchKeys.current(baseUrl) }),
  });
}

export function useDeclineMatch(baseUrl: string = apiBaseUrl) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => declineMatch(baseUrl),
    onSuccess: () => queryClient.setQueryData(matchKeys.current(baseUrl), null),
  });
}

/** The live connection while queued: connecting, connected, coming back, or given up (polling carries on). */
export type LobbyLink = "connecting" | "live" | "reconnecting" | "offline";

/**
 * The guest's current search, kept up to date by the lobby connection and a slow poll.
 * The connection is only open while queued; closing it (leaving the screen) lets the API drop the search after 15 seconds.
 */
export function useCurrentSearch({ baseUrl = apiBaseUrl, connect = createLobbyConnection }: { baseUrl?: string; connect?: LobbyConnectionFactory } = {}) {
  const queryClient = useQueryClient();
  const query = useQuery(currentTicketQueryOptions(baseUrl, queryClient));
  const [link, setLink] = useState<LobbyLink>("connecting");
  const queued = query.data?.status === "queued";

  useEffect(() => {
    if (!queued) return;
    let active = true;
    let connection: LobbyConnection | null = null;
    const currentKey = matchKeys.current(baseUrl);

    const apply = (value: unknown) => {
      if (!active) return;
      const ticket = value === null ? null : parseMatchTicket(value);
      if (value !== null && !ticket) return;
      queryClient.setQueryData(currentKey, settleTicket(queryClient.getQueryData<MatchTicket | null>(currentKey), ticket, Date.now()));
    };

    async function open() {
      setLink("connecting");
      try {
        for (let tries = 0; ; tries++) {
          const csrf = await getCsrfToken(baseUrl);
          if (!active) return;
          const next = connect(baseUrl, csrf);
          connection = next;
          next.on("MatchFound", apply);
          next.on("TicketChanged", apply);
          next.onReconnecting(() => active && setLink("reconnecting"));
          next.onReconnected(() => {
            if (!active) return;
            setLink("live");
            void queryClient.invalidateQueries({ queryKey: currentKey });
          });
          next.onClose(() => {
            if (!active) return;
            setLink("offline");
            void queryClient.invalidateQueries({ queryKey: guestKeys.all });
          });
          try {
            await next.start();
            if (active) setLink("live");
            return;
          } catch (error) {
            if (tries === 0 && isStaleTokenError(error)) {
              resetCsrfToken();
              continue;
            }
            throw error;
          }
        }
      } catch {
        if (active) setLink("offline");
      }
    }

    void open();
    return () => {
      active = false;
      void connection?.stop();
    };
  }, [queued, baseUrl, connect, queryClient]);

  return { ...query, link: queued ? link : ("live" as LobbyLink) };
}
