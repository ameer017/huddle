import type { ActivityPlayer, ActivitySnapshot } from "./activities.api";
import { activityById, type ActivityId } from "./activities.catalog";

/**
 * What the room shows for its game.
 * - pick: no game yet; you're the host of an ordinary room, so you can start one
 * - waitHost: no game yet; the host picks
 * - ready: set up and waiting to start (matched rooms), or enough people for another round
 * - play: a phase you act in, or watch a reveal
 * - talk: talk time after a reveal; chat is the main thing
 * - results: the game finished
 * - stopped: the game ended early
 */
export type ActivityMode = "pick" | "waitHost" | "ready" | "play" | "talk" | "results" | "stopped";

export function activityMode(snapshot: ActivitySnapshot | null | undefined, { isHost }: { isHost: boolean }): ActivityMode {
  if (!snapshot) return isHost ? "pick" : "waitHost";
  if (snapshot.status === "abandoned" || snapshot.phase === "abandoned") return "stopped";
  if (snapshot.status === "completed" || snapshot.phase === "completed") return "results";
  if (snapshot.status === "pending" || snapshot.phase === "lobby") return "ready";
  if (snapshot.phase === "discussion") return "talk";
  return "play";
}

/** Who can press Start: anyone in a matched room, the host anywhere else. */
export function canStart(roomType: "public" | "private" | "matched", isHost: boolean): boolean {
  return roomType === "matched" || isHost;
}

/** Whole seconds left in the current phase, never below zero. */
export function secondsLeft(endsAt: string | null, now: number): number | null {
  if (!endsAt) return null;
  return Math.max(0, Math.ceil((Date.parse(endsAt) - now) / 1000));
}

/** Players by id, for turning the server's ids into names and avatars. */
export function playerIndex(players: ActivityPlayer[]): Map<string, ActivityPlayer> {
  return new Map(players.map((player) => [player.publicId, player]));
}

/** Highest score first; ties keep the server's order. */
export function ranked(players: ActivityPlayer[]): ActivityPlayer[] {
  return players
    .map((player, index) => ({ player, index }))
    .sort((a, b) => b.player.score - a.player.score || a.index - b.index)
    .map(({ player }) => player);
}

/** Enough people for this game? The server counts room members (matched rooms: the game's players). */
export function enoughPlayers(activity: ActivityId, count: number): boolean {
  return count >= activityById(activity).players.min;
}

/** How many have answered this phase, as the server counts it. */
export function submittedCount(snapshot: ActivitySnapshot): { done: number; of: number } {
  return { done: snapshot.state.submittedCount, of: snapshot.state.playerCount };
}
