"use client";

import { skipToken, useQuery, useQueryClient } from "@tanstack/react-query";
import { useCallback, useEffect, useRef, useState } from "react";
import { getCsrfToken } from "@/features/guest/guest.api";
import { guestKeys } from "@/features/guest/guest.queries";
import { apiBaseUrl } from "@/lib/lib.config";
import { joinPublicRoom, MESSAGE_MAX, parseRoomSnapshot, RoomApiError, isRoomApiError, type RoomErrorKind, type RoomSnapshot } from "./rooms.api";
import { createSignalRConnection, hubErrorKind, type RoomConnection, type RoomConnectionFactory } from "./rooms.hub";
import { addMessage, applyPresence, applyTyping, fromSnapshot, removeTyping, type LiveRoom } from "./rooms.live-state";
import { roomKeys } from "./rooms.queries";

/**
 * Where the room screen is:
 * - joining: connecting and asking for the room
 * - live: connected
 * - reconnecting: the connection dropped and is coming back; sending waits
 * - offline: it gave up; "Try again" starts over
 * - closed: the host closed the room, or it expired
 * - failed: the room can't be opened (see `failure`)
 */
export type LiveRoomStatus = "joining" | "live" | "reconnecting" | "offline" | "closed" | "failed";

/** The API forgets someone is typing after 8 seconds; the screen does the same in case "stopped" never arrives. */
export const TYPING_TTL_MS = 8_000;
/** While someone keeps typing, tell the room again at most this often. */
const TYPING_REPEAT_MS = 4_000;
/** Typing counts as stopped after this long without a key press. */
const TYPING_IDLE_MS = 2_500;

async function joinRoom(connection: RoomConnection, publicId: string): Promise<RoomSnapshot> {
  const snapshot = parseRoomSnapshot(await connection.invoke("JoinRoom", publicId));
  if (!snapshot) throw new RoomApiError("server");
  return snapshot;
}

export function useLiveRoom(publicId: string, { baseUrl = apiBaseUrl, connect = createSignalRConnection }: { baseUrl?: string; connect?: RoomConnectionFactory | undefined } = {}) {
  const queryClient = useQueryClient();
  const key = roomKeys.live(baseUrl, publicId);
  const { data: room } = useQuery<LiveRoom>({ queryKey: key, queryFn: skipToken, staleTime: Infinity, gcTime: 0 });

  const [status, setStatus] = useState<LiveRoomStatus>("joining");
  const [failure, setFailure] = useState<RoomErrorKind | null>(null);
  const [attempt, setAttempt] = useState(0);
  const connectionRef = useRef<RoomConnection | null>(null);
  const typingTimers = useRef(new Map<string, ReturnType<typeof setTimeout>>());

  const update = useCallback(
    (change: (room: LiveRoom) => LiveRoom) => queryClient.setQueryData<LiveRoom>(roomKeys.live(baseUrl, publicId), (current) => (current ? change(current) : current)),
    [queryClient, baseUrl, publicId],
  );

  useEffect(() => {
    let active = true;
    let connection: RoomConnection | null = null;
    const timers = typingTimers.current;
    const liveKey = roomKeys.live(baseUrl, publicId);
    const put = (snapshot: RoomSnapshot) => queryClient.setQueryData<LiveRoom>(liveKey, (previous) => fromSnapshot(snapshot, previous));
    const change = (fn: (room: LiveRoom) => LiveRoom) => queryClient.setQueryData<LiveRoom>(liveKey, (current) => (current ? fn(current) : current));

    const fail = (kind: RoomErrorKind) => {
      if (!active) return;
      setFailure(kind);
      if (kind === "unauthorized") {
        // The guest session ended: the gate notices and shows "session ended".
        void queryClient.invalidateQueries({ queryKey: guestKeys.all });
      }
      setStatus(kind === "unavailable" ? "closed" : kind === "unreachable" ? "offline" : "failed");
    };

    async function open() {
      setStatus("joining");
      setFailure(null);
      try {
        const csrf = await getCsrfToken(baseUrl);
        if (!active) return;
        connection = connect(baseUrl, csrf);
        connectionRef.current = connection;

        connection.on("MessageReceived", (message) => change((current) => addMessage(current, message)));
        connection.on("PresenceChanged", (event) => change((current) => applyPresence(current, event)));
        connection.on("TypingChanged", (event) => {
          change((current) => applyTyping(current, event));
          const id = typeof event === "object" && event !== null ? (event as { publicId?: unknown }).publicId : undefined;
          if (typeof id !== "string") return;
          clearTimeout(timers.get(id));
          timers.set(id, setTimeout(() => change((current) => removeTyping(current, id)), TYPING_TTL_MS));
        });
        connection.on("RoomClosed", () => active && setStatus("closed"));
        connection.onReconnecting(() => active && setStatus("reconnecting"));
        connection.onReconnected(() => {
          // A new connection has to join the room again; the fresh snapshot fills in anything missed.
          if (!active || !connection) return;
          joinRoom(connection, publicId)
            .then((snapshot) => {
              if (!active) return;
              put(snapshot);
              setStatus("live");
            })
            .catch((error) => fail(hubErrorKind(error)));
        });
        connection.onClose(() => {
          if (!active) return;
          setStatus("offline");
          // The server drops the connection when the guest session is gone; check it.
          void queryClient.invalidateQueries({ queryKey: guestKeys.all });
        });

        await connection.start();
        if (!active) return;

        let snapshot: RoomSnapshot;
        try {
          snapshot = await joinRoom(connection, publicId);
        } catch (error) {
          // Not a member yet: a public room can be joined from its link. A private one needs an invite.
          if (hubErrorKind(error) !== "notFound") throw error;
          await joinPublicRoom(baseUrl, publicId);
          snapshot = await joinRoom(connection, publicId);
        }
        if (!active) return;
        put(snapshot);
        setStatus(snapshot.room.status === "active" ? "live" : "closed");
      } catch (error) {
        fail(isRoomApiError(error) ? error.kind : error instanceof Error && /fetch|network|connect/i.test(error.message) ? "unreachable" : hubErrorKind(error));
      }
    }

    void open();
    return () => {
      active = false;
      for (const timer of timers.values()) clearTimeout(timer);
      timers.clear();
      connectionRef.current = null;
      void connection?.stop().catch(() => undefined);
    };
  }, [baseUrl, publicId, connect, queryClient, attempt]);

  const retry = useCallback(() => setAttempt((count) => count + 1), []);

  /** Sends a message. Resolves false (and leaves the draft alone) if it didn't go through. */
  const send = useCallback(
    async (body: string): Promise<RoomErrorKind | null> => {
      const text = body.trim();
      const connection = connectionRef.current;
      if (!text || text.length > MESSAGE_MAX || !connection) return "invalid";
      try {
        const message = await connection.invoke("SendMessage", publicId, text);
        update((current) => addMessage(current, message));
        return null;
      } catch (error) {
        return hubErrorKind(error);
      }
    },
    [publicId, update],
  );

  // Typing: tell the room when typing starts (again every few seconds while it goes on) and when it stops.
  const typingState = useRef<{ lastSent: number; idle?: ReturnType<typeof setTimeout> }>({ lastSent: 0 });
  const stopTyping = useCallback(() => {
    const state = typingState.current;
    clearTimeout(state.idle);
    if (state.lastSent === 0) return;
    state.lastSent = 0;
    void connectionRef.current?.invoke("StopTyping", publicId).catch(() => undefined);
  }, [publicId]);

  const typing = useCallback(() => {
    const state = typingState.current;
    const now = Date.now();
    if (now - state.lastSent > TYPING_REPEAT_MS) {
      state.lastSent = now;
      void connectionRef.current?.invoke("StartTyping", publicId).catch(() => undefined);
    }
    clearTimeout(state.idle);
    state.idle = setTimeout(stopTyping, TYPING_IDLE_MS);
  }, [publicId, stopTyping]);

  useEffect(() => () => clearTimeout(typingState.current.idle), []);

  return { room, status, failure, retry, send, typing, stopTyping };
}
