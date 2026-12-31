"use client";

import { skipToken, useQuery, useQueryClient } from "@tanstack/react-query";
import { useCallback, useEffect, useRef, useState } from "react";
import { getCsrfToken, resetCsrfToken, type GuestProfile } from "@/features/guest/guest.api";
import { guestKeys } from "@/features/guest/guest.queries";
import { apiBaseUrl } from "@/lib/lib.config";
import { joinPublicRoom, MESSAGE_MAX, parseRoomSnapshot, RoomApiError, isRoomApiError, type ChatMessage, type RoomErrorKind, type RoomSnapshot } from "./rooms.api";
import { createSignalRConnection, hubErrorKind, isStaleTokenError, type RoomConnection, type RoomConnectionFactory } from "./rooms.hub";
import { addMessage, addNotice, addPendingMessage, applyPresence, applyTyping, dropPendingMessage, fromSnapshot, readPresenceEvent, removeTyping, type LiveRoom } from "./rooms.live-state";
import { roomKeys } from "./rooms.queries";

/**
 * Where the room screen is:
 * - joining: connecting and asking for the room
 * - live: connected
 * - reconnecting: the connection dropped and is coming back; sending waits
 * - offline: it gave up; "Try again" starts over
 * - closed: the host closed the room, or it expired (also while you're in it)
 * - removed: the host took this guest out of the room
 * - failed: the room can't be opened (see `failure`)
 */
export type LiveRoomStatus = "joining" | "live" | "reconnecting" | "offline" | "closed" | "removed" | "failed";

/** Reads a ModerationNotice: the host removed or muted this guest. */
export function readModerationNotice(raw: unknown): "kicked" | "muted" | null {
  if (typeof raw !== "object" || raw === null) return null;
  const action = (raw as Record<string, unknown>).action;
  return action === "kicked" || action === "muted" ? action : null;
}

/** The API forgets someone is typing after 8 seconds; the screen does the same in case "stopped" never arrives. */
export const TYPING_TTL_MS = 8_000;
/** While someone keeps typing, tell the room again at most this often. */
const TYPING_REPEAT_MS = 4_000;
/** Typing counts as stopped after this long without a key press. */
const TYPING_IDLE_MS = 2_500;
/** "Headed out" waits this long, so a quick reconnect doesn't show as leaving and coming back. */
export const LEFT_NOTICE_DELAY_MS = 5_000;
/** After someone leaves, ask for the room again this soon (several leaving at once make one request). */
export const SNAPSHOT_REFRESH_MS = 800;
/** setTimeout can't wait longer than about 24.8 days. */
const MAX_TIMER_MS = 2_147_483_647;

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
  /** The host muted this guest: they can read but not send. Each room snapshot says so, as do the live notice and a refused send. */
  const [mutedByHost, setMutedByHost] = useState(false);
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
    const leftNotices = new Map<string, ReturnType<typeof setTimeout>>();
    let refreshTimer: ReturnType<typeof setTimeout> | undefined;

    // Events that arrive before the room has loaded wait here, then play over the snapshot in order.
    let waiting: ((room: LiveRoom) => LiveRoom)[] | null = [];
    const change = (fn: (room: LiveRoom) => LiveRoom) => {
      if (waiting) waiting.push(fn);
      else queryClient.setQueryData<LiveRoom>(liveKey, (current) => (current ? fn(current) : current));
    };
    const put = (snapshot: RoomSnapshot) => {
      setMutedByHost(snapshot.isMuted);
      const queued = waiting ?? [];
      waiting = null;
      queryClient.setQueryData<LiveRoom>(liveKey, (previous) => queued.reduce((room, fn) => fn(room), fromSnapshot(snapshot, previous)));
    };

    const fail = (kind: RoomErrorKind) => {
      if (!active) return;
      setFailure(kind);
      if (kind === "unauthorized") {
        // The guest session ended: the gate notices and shows "session ended".
        void queryClient.invalidateQueries({ queryKey: guestKeys.all });
      }
      setStatus(kind === "unavailable" ? "closed" : kind === "unreachable" ? "offline" : "failed");
    };

    // "left" doesn't say whether someone dropped off or really left, so ask the API for the room again.
    const refreshSoon = () => {
      clearTimeout(refreshTimer);
      refreshTimer = setTimeout(() => {
        const current = connection;
        if (!active || !current) return;
        current
          .invoke("GetSnapshot", publicId)
          .then((raw) => {
            const snapshot = parseRoomSnapshot(raw);
            if (active && snapshot) put(snapshot);
          })
          .catch(() => undefined);
      }, SNAPSHOT_REFRESH_MS);
    };

    const onPresence = (raw: unknown) => {
      const event = readPresenceEvent(raw);
      if (!event) return;
      const { guest, state } = event;
      const id = guest.publicId;
      const at = new Date();
      if (state === "left") {
        change((current) => applyPresence(current, raw, at, { notice: false }));
        // A reconnect looks like leaving and joining again; only say "headed out" if they stay gone.
        clearTimeout(leftNotices.get(id));
        leftNotices.set(
          id,
          setTimeout(() => {
            leftNotices.delete(id);
            change((current) => addNotice(current, "left", guest, at.toISOString()));
          }, LEFT_NOTICE_DELAY_MS),
        );
        refreshSoon();
        return;
      }
      const cameBack = leftNotices.has(id);
      clearTimeout(leftNotices.get(id));
      leftNotices.delete(id);
      change((current) => applyPresence(current, raw, at, { notice: !cameBack }));
    };

    async function rejoin(target: RoomConnection) {
      waiting = waiting ?? [];
      const snapshot = await joinRoom(target, publicId);
      if (!active) return;
      put(snapshot);
      setStatus(snapshot.room.status === "active" ? "live" : "closed");
    }

    async function startConnection(): Promise<RoomConnection> {
      // An API restart makes the saved anti-forgery token stale; get a fresh one and try once more.
      for (let tries = 0; ; tries++) {
        const csrf = await getCsrfToken(baseUrl);
        if (!active) throw new RoomApiError("server");
        const next = connect(baseUrl, csrf);
        try {
          wire(next);
          await next.start();
          return next;
        } catch (error) {
          if (tries === 0 && isStaleTokenError(error)) {
            resetCsrfToken();
            continue;
          }
          throw error;
        }
      }
    }

    function wire(target: RoomConnection) {
      connection = target;
      connectionRef.current = target;
      target.on("MessageReceived", (message) => change((current) => addMessage(current, message)));
      target.on("PresenceChanged", onPresence);
      target.on("TypingChanged", (event) => {
        change((current) => applyTyping(current, event));
        const id = typeof event === "object" && event !== null ? (event as { publicId?: unknown }).publicId : undefined;
        if (typeof id !== "string") return;
        clearTimeout(timers.get(id));
        timers.set(id, setTimeout(() => change((current) => removeTyping(current, id)), TYPING_TTL_MS));
      });
      target.on("RoomClosed", () => active && setStatus("closed"));
      target.on("ModerationNotice", (raw) => {
        if (!active) return;
        const notice = readModerationNotice(raw);
        if (notice === "kicked") setStatus("removed");
        if (notice === "muted") setMutedByHost(true);
      });
      target.onReconnecting(() => active && setStatus("reconnecting"));
      target.onReconnected(() => {
        // A new connection has to join the room again; the fresh snapshot fills in anything missed.
        if (active && connection === target) void rejoin(target).catch((error) => fail(hubErrorKind(error)));
      });
      target.onClose(() => {
        if (!active || connection !== target) return;
        setStatus("offline");
        // The server drops the connection when the guest session is gone; check it.
        void queryClient.invalidateQueries({ queryKey: guestKeys.all });
      });
    }

    async function open() {
      setStatus("joining");
      setFailure(null);
      try {
        const live = await startConnection();
        if (!active) return;
        try {
          await rejoin(live);
        } catch (error) {
          // Not a member yet: a public room can be joined from its link. A private one needs an invite.
          if (hubErrorKind(error) !== "notFound") throw error;
          await joinPublicRoom(baseUrl, publicId);
          await rejoin(live);
        }
      } catch (error) {
        fail(isRoomApiError(error) ? error.kind : error instanceof Error && /fetch|network|connect/i.test(error.message) ? "unreachable" : hubErrorKind(error));
      }
    }

    void open();
    return () => {
      active = false;
      for (const timer of timers.values()) clearTimeout(timer);
      timers.clear();
      for (const timer of leftNotices.values()) clearTimeout(timer);
      clearTimeout(refreshTimer);
      connectionRef.current = null;
      void connection?.stop().catch(() => undefined);
    };
  }, [baseUrl, publicId, connect, queryClient, attempt]);

  // Rooms close on their own after 24 hours: switch to "this room has closed" when that time comes.
  const expiresAt = room?.room.expiresAt;
  useEffect(() => {
    if (!expiresAt || (status !== "live" && status !== "reconnecting")) return;
    const left = Date.parse(expiresAt) - Date.now();
    if (Number.isNaN(left)) return;
    const timer = setTimeout(() => setStatus("closed"), Math.max(0, Math.min(left, MAX_TIMER_MS)));
    return () => clearTimeout(timer);
  }, [expiresAt, status]);

  const retry = useCallback(() => {
    // Start over with a fresh anti-forgery token too: the old one may be from before an API restart.
    resetCsrfToken();
    setAttempt((count) => count + 1);
  }, []);

  /**
   * A send refused as "not found" means this guest is no longer in the room, but not always because the host removed them.
   * Trying to join again tells them apart: the API refuses a removed guest with "You cannot join this room".
   * Anything else reloads the room, which either puts them back or shows what really happened.
   */
  const checkRemoved = useCallback(async () => {
    try {
      await joinPublicRoom(baseUrl, publicId);
    } catch (error) {
      if (isRoomApiError(error, "banned")) {
        setStatus("removed");
        return;
      }
    }
    retry();
  }, [baseUrl, publicId, retry]);

  /** Sends a message. The bubble shows straight away; a failure takes it back. */
  const send = useCallback(
    async (body: string): Promise<RoomErrorKind | null> => {
      const text = body.trim();
      const connection = connectionRef.current;
      if (!text || text.length > MESSAGE_MAX || !connection) return "invalid";
      const guest = queryClient.getQueryData<GuestProfile>(guestKeys.session(baseUrl));
      const pending: ChatMessage | null =
        guest?.nickname && guest.avatarId
          ? { senderPublicId: guest.publicId, nickname: guest.nickname, avatarId: guest.avatarId, body: text, createdAt: new Date().toISOString(), pendingId: crypto.randomUUID() }
          : null;
      if (pending) update((current) => addPendingMessage(current, pending));
      try {
        const message = await connection.invoke("SendMessage", publicId, text);
        update((current) => addMessage(current, message));
        return null;
      } catch (error) {
        if (pending?.pendingId) update((current) => dropPendingMessage(current, pending.pendingId!));
        const kind = hubErrorKind(error);
        if (kind === "muted") setMutedByHost(true);
        if (kind === "notFound") void checkRemoved();
        return kind;
      }
    },
    [baseUrl, publicId, queryClient, update, checkRemoved],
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

  return { room, status, failure, retry, send, typing, stopTyping, mutedByHost };
}
