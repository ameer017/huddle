"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useCallback, useEffect, useRef, useState } from "react";
import { getCsrfToken, resetCsrfToken } from "@/features/guest/guest.api";
import { createHubConnectionFactory, isStaleTokenError, type RoomConnection, type RoomConnectionFactory } from "@/features/rooms/rooms.hub";
import { apiBaseUrl } from "@/lib/lib.config";
import { isActivityApiError, parseActivitySnapshot, startActivity, submitActivity, type ActivityAction, type ActivitySnapshot } from "./activities.api";
import type { ActivityId } from "./activities.catalog";
import { activityKeys, roomActivityQueryOptions } from "./activities.queries";

/** The live game connection. */
export const createActivityConnection: RoomConnectionFactory = createHubConnectionFactory("/hubs/activity");

export type ActivityLinkStatus = "connecting" | "live" | "reconnecting" | "offline";

/** How long to wait before trying to join the game's live updates again after a failed try. */
const JOIN_RETRY_MS = 3_000;

/** A little after a phase's deadline, ask again in case the live update didn't arrive. */
const DEADLINE_GRACE_MS = 2_500;

/**
 * One room's game: the server's snapshot, kept current over the activity connection, plus starting and answering.
 * The server decides everything (phases, timers, answers, roles, scores); this only shows what it sends.
 */
export function useRoomActivity(
  publicId: string,
  { baseUrl = apiBaseUrl, connect = createActivityConnection }: { baseUrl?: string; connect?: RoomConnectionFactory | undefined } = {},
) {
  const queryClient = useQueryClient();
  const key = activityKeys.room(baseUrl, publicId);
  const [link, setLink] = useState<ActivityLinkStatus>("connecting");
  const query = useQuery(roomActivityQueryOptions(baseUrl, publicId, { live: link === "live" }));
  const connection = useRef<RoomConnection | null>(null);
  const joined = useRef(false);
  // Bumped after a failed join, so the retry below runs again even when nothing else changed.
  const [joinFailures, setJoinFailures] = useState(0);

  const accept = useCallback(
    (raw: unknown) => {
      const snapshot = parseActivitySnapshot(raw);
      if (snapshot && snapshot.roomPublicId === publicId) queryClient.setQueryData(activityKeys.room(baseUrl, publicId), snapshot);
    },
    [baseUrl, publicId, queryClient],
  );

  const joining = useRef<Promise<void> | null>(null);

  /** Joining only works once a game exists, so it's tried again whenever one appears. One attempt at a time. */
  const join = useCallback(() => {
    const target = connection.current;
    if (!target) return Promise.resolve();
    joining.current ??= (async () => {
      try {
        accept(await target.invoke("JoinActivity", publicId));
        joined.current = true;
      } catch {
        joined.current = false;
        setJoinFailures((count) => count + 1);
      } finally {
        joining.current = null;
      }
    })();
    return joining.current;
  }, [accept, publicId]);

  useEffect(() => {
    let active = true;
    let current: RoomConnection | null = null;
    const open = async () => {
      for (let tries = 0; tries < 2 && active; tries++) {
        try {
          const csrf = await getCsrfToken(baseUrl);
          const next = connect(baseUrl, csrf);
          next.on("ActivityState", (raw) => active && accept(raw));
          next.onReconnecting(() => active && setLink("reconnecting"));
          next.onReconnected(() => {
            if (!active) return;
            setLink("live");
            joined.current = false;
            void join();
            void queryClient.invalidateQueries({ queryKey: activityKeys.room(baseUrl, publicId) });
          });
          next.onClose(() => active && setLink("offline"));
          await next.start();
          if (!active) {
            void next.stop();
            return;
          }
          current = next;
          connection.current = next;
          setLink("live");
          await join();
          return;
        } catch (error) {
          if (tries === 0 && isStaleTokenError(error)) {
            resetCsrfToken();
            continue;
          }
          if (active) setLink("offline");
          return;
        }
      }
    };
    void open();
    return () => {
      active = false;
      connection.current = null;
      joined.current = false;
      current?.off("ActivityState");
      void current?.stop();
    };
  }, [accept, baseUrl, connect, join, publicId, queryClient]);

  const snapshot = query.data;

  // A game appeared (someone started one) before we were listening: join it so the rest arrives live.
  // A failed join is tried again a few seconds later, for as long as there's a game and the connection is up.
  const hasGame = Boolean(snapshot);
  useEffect(() => {
    if (!hasGame || link !== "live" || joined.current) return;
    if (joinFailures === 0) {
      void join();
      return;
    }
    const timer = setTimeout(() => void join(), JOIN_RETRY_MS);
    return () => clearTimeout(timer);
  }, [hasGame, link, join, joinFailures]);

  // Safety net: if a deadline passes and nothing new arrives, read the game again (the server moves it on when asked).
  const endsAt = snapshot?.endsAt ?? null;
  useEffect(() => {
    if (!endsAt) return;
    const wait = Date.parse(endsAt) - Date.now() + DEADLINE_GRACE_MS;
    const timer = setTimeout(() => void queryClient.invalidateQueries({ queryKey: activityKeys.room(baseUrl, publicId) }), Math.max(DEADLINE_GRACE_MS, Math.min(wait, 120_000)));
    return () => clearTimeout(timer);
  }, [endsAt, baseUrl, publicId, queryClient]);

  const settle = useCallback(
    (error: unknown) => {
      // The round moved on, or someone else got there first: show what's true now.
      if (isActivityApiError(error, "closed") || isActivityApiError(error, "alreadySent") || isActivityApiError(error, "started")) {
        void queryClient.invalidateQueries({ queryKey: key });
      }
    },
    [key, queryClient],
  );

  const start = useMutation({
    mutationFn: (input: { activity?: ActivityId; category?: number }) => startActivity(baseUrl, publicId, input),
    onSuccess: (next) => {
      queryClient.setQueryData(key, next);
      if (!joined.current) void join();
    },
    onError: settle,
  });

  const submit = useMutation({
    mutationFn: (action: ActivityAction) => submitActivity(baseUrl, publicId, action),
    onSuccess: (next) => queryClient.setQueryData(key, next),
    onError: settle,
  });

  return { snapshot: snapshot as ActivitySnapshot | null | undefined, query, link, start, submit };
}

/** The current time, ticking every second while there's a deadline to count down to. */
export function useNow(active: boolean): number {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    if (!active) return;
    const timer = setInterval(() => setNow(Date.now()), 250);
    return () => clearInterval(timer);
  }, [active]);
  return now;
}
