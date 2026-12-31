import { HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from "@microsoft/signalr";
import type { RoomErrorKind } from "./rooms.api";

/**
 * The parts of a live connection the room screen uses. The real one wraps SignalR;
 * tests pass a fake, so the room can be tested without a server.
 */
export type RoomConnection = {
  start(): Promise<void>;
  stop(): Promise<void>;
  invoke(method: string, ...args: unknown[]): Promise<unknown>;
  on(event: string, handler: (...args: unknown[]) => void): void;
  off(event: string): void;
  onReconnecting(handler: () => void): void;
  onReconnected(handler: () => void): void;
  onClose(handler: (error?: Error) => void): void;
};

export type RoomConnectionFactory = (baseUrl: string, csrfToken: string) => RoomConnection;

/** Tries again straight away, then after 2, 5, 10, 15 and 30 seconds (about a minute in all), before showing "Lost the connection". */
export const RECONNECT_DELAYS_MS = [0, 2_000, 5_000, 10_000, 15_000, 30_000];

/**
 * A live connection to one of the API's hubs. The guest cookie goes along with it (the browser sends it, the app never sees it);
 * the anti-forgery header is only needed on the opening handshake.
 */
export function createHubConnectionFactory(path: string): RoomConnectionFactory {
  return (baseUrl, csrfToken) => {
    const connection: HubConnection = new HubConnectionBuilder()
      .withUrl(`${baseUrl}${path}`, { withCredentials: true, headers: { "X-CSRF-Token": csrfToken } })
      .withAutomaticReconnect(RECONNECT_DELAYS_MS)
      .configureLogging(LogLevel.None)
      .build();
    return {
      start: () => (connection.state === HubConnectionState.Disconnected ? connection.start() : Promise.resolve()),
      stop: () => connection.stop(),
      invoke: (method, ...args) => connection.invoke(method, ...args),
      on: (event, handler) => connection.on(event, handler),
      off: (event) => connection.off(event),
      onReconnecting: (handler) => connection.onreconnecting(() => handler()),
      onReconnected: (handler) => connection.onreconnected(() => handler()),
      onClose: (handler) => connection.onclose((error) => handler(error)),
    };
  };
}

/** The room chat connection. */
export const createSignalRConnection: RoomConnectionFactory = createHubConnectionFactory("/hubs/room");

/** The hub's error messages, matched to the same kinds the HTTP calls use. */
const hubErrors: [RegExp, RoomErrorKind][] = [
  [/Room was not found/i, "notFound"],
  [/Room is full/i, "full"],
  [/Room is not available/i, "unavailable"],
  [/Room access is denied/i, "forbidden"],
  [/Guest session is not active|Onboarding is required|Age attestation is required/i, "unauthorized"],
  [/Too many requests/i, "rateLimited"],
  [/You are muted in this room/i, "muted"],
  [/You cannot join this room/i, "banned"],
  // The API's own wording when a message is empty, too long, or has characters it refuses.
  [/(^|HubException: )Message (is required|must be|contains invalid)/i, "invalid"],
];

/** The handshake was turned away for its anti-forgery token, usually because the API restarted since we got it. */
export function isStaleTokenError(error: unknown): boolean {
  const message = error instanceof Error ? error.message : String(error ?? "");
  return /CSRF|anti-?forgery|negotiat\w*[^]*?(400|Bad Request)/i.test(message);
}

export function hubErrorKind(error: unknown): RoomErrorKind {
  const message = error instanceof Error ? error.message : String(error ?? "");
  for (const [pattern, kind] of hubErrors) if (pattern.test(message)) return kind;
  return "server";
}
