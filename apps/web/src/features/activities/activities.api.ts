import { isGuestApiError, isRecord, readJson, send, sendProtected, type ApiOptions } from "@/features/guest/guest.api";
import type { ActivityId } from "./activities.catalog";

/** Where a game is. "lobby" means set up but not started; "discussion" is talk time after a reveal. */
export type ActivityPhase = "lobby" | "voting" | "answering" | "roles" | "clues" | "discussion" | "revealing" | "completed" | "abandoned";
export type ActivityStatus = "pending" | "in_progress" | "revealing" | "completed" | "abandoned";

export type ActivityPlayer = { publicId: string; nickname: string; avatarId: string; score: number; submitted: boolean };

export type WouldYouRatherState = {
  game: "would-you-rather";
  prompt: string;
  optionA: string;
  optionB: string;
  submittedCount: number;
  playerCount: number;
  /** Only once the round is revealed. */
  votesA: number | null;
  votesB: number | null;
  votes: { publicId: string; vote: "a" | "b" }[] | null;
  /** Your own vote, from the server. */
  myVote: "a" | "b" | null;
};

export type TriviaState = {
  game: "trivia";
  prompt: string;
  options: string[];
  submittedCount: number;
  playerCount: number;
  /** Only once the round is revealed. */
  correctIndex: number | null;
  answers: { publicId: string; optionIndex: number; correct: boolean }[] | null;
  leaderboard: { publicId: string; score: number }[];
  /** Your own answer, from the server. */
  myAnswer: number | null;
};

export type ImpostorState = {
  game: "impostor";
  category: string;
  submittedCount: number;
  playerCount: number;
  /** Shown from talk time on. */
  clues: { publicId: string; clue: string }[] | null;
  /** Only at the reveal. */
  votes: { publicId: string; targetPublicId: string }[] | null;
  impostorPublicId: string | null;
  word: string | null;
  outcome: "civilians" | "impostor" | null;
  /** Your own card. Civilians get the word; the impostor never does. */
  myRole: "civilian" | "impostor" | null;
  myWord: string | null;
  myClue: string | null;
  myVote: string | null;
};

export type GameState = WouldYouRatherState | TriviaState | ImpostorState;

/** One room's game, as the server shows it to this guest. Answers and roles only appear once the server reveals them. */
export type ActivitySnapshot = {
  roomPublicId: string;
  activity: ActivityId;
  status: ActivityStatus;
  round: number;
  phase: ActivityPhase;
  endsAt: string | null;
  players: ActivityPlayer[];
  state: GameState;
};

/** What a player sends. Only the field for the current phase; the server works out who sent it. */
export type ActivityAction = { vote: "a" | "b" } | { optionIndex: number } | { clue: string } | { targetPublicId: string };

export type TriviaCategory = { id: number; name: string };

/**
 * Why a game request failed.
 * - notFound: the room is gone or this guest isn't in it
 * - notEnough: fewer players than the game needs
 * - started: someone already started it
 * - closed: this phase isn't taking answers any more (usually the timer ran out)
 * - alreadySent: you already answered this round
 * - clueLength / clueOneWord / selfVote: the server refused what was sent
 * - forbidden: only the host can start a game in this room
 * - invalid: anything else the server refused
 */
export type ActivityErrorKind =
  | "unauthorized"
  | "notFound"
  | "forbidden"
  | "notEnough"
  | "started"
  | "closed"
  | "alreadySent"
  | "clueLength"
  | "clueOneWord"
  | "selfVote"
  | "invalid"
  | "rateLimited"
  | "unreachable"
  | "server";

export class ActivityApiError extends Error {
  readonly kind: ActivityErrorKind;
  readonly status?: number;

  constructor(kind: ActivityErrorKind, status?: number) {
    super(`Activity request failed: ${kind}${status ? ` (HTTP ${status})` : ""}`);
    this.name = "ActivityApiError";
    this.kind = kind;
    this.status = status;
  }
}

export function isActivityApiError(error: unknown, kind?: ActivityErrorKind): error is ActivityApiError {
  return error instanceof ActivityApiError && (kind === undefined || error.kind === kind);
}

/** The API's own wording for each refusal, matched exactly. */
const refusals: [RegExp, ActivityErrorKind][] = [
  [/^Not enough players to start\.$/, "notEnough"],
  [/^Activity has already started\.$/, "started"],
  [/(is not accepting|not in progress)/, "closed"],
  [/already submitted\.$/, "alreadySent"],
  [/^Clue must be 1 to 40 characters\.$|^Clue is required\.$/, "clueLength"],
  [/^Clue must be one word\.$/, "clueOneWord"],
  [/^You cannot vote for yourself\.$/, "selfVote"],
];

function refusal(title: string, fallback: ActivityErrorKind, status: number): ActivityApiError {
  for (const [pattern, kind] of refusals) if (pattern.test(title)) return new ActivityApiError(kind, status);
  return new ActivityApiError(fallback, status);
}

function failure(status: number, body: unknown): ActivityApiError {
  const title = isRecord(body) && typeof body.title === "string" ? body.title : "";
  if (status === 401) return new ActivityApiError("unauthorized", status);
  if (status === 403) return new ActivityApiError("forbidden", status);
  if (status === 404) return new ActivityApiError("notFound", status);
  if (status === 409) return refusal(title, "closed", status);
  if (status === 400) return refusal(title, "invalid", status);
  if (status === 429) return new ActivityApiError("rateLimited", status);
  return new ActivityApiError("server", status);
}

async function guard<T>(run: () => Promise<T>): Promise<T> {
  try {
    return await run();
  } catch (error) {
    if (isGuestApiError(error, "unreachable")) throw new ActivityApiError("unreachable");
    if (isGuestApiError(error)) throw new ActivityApiError("server", error.status);
    throw error;
  }
}

const str = (value: unknown): value is string => typeof value === "string";
const num = (value: unknown): value is number => typeof value === "number" && Number.isFinite(value);
const optNum = (value: unknown): number | null | undefined => (value === null || value === undefined ? null : num(value) ? value : undefined);
const optStr = (value: unknown): string | null | undefined => (value === null || value === undefined ? null : str(value) ? value : undefined);
const isTimestamp = (value: unknown): value is string => str(value) && Number.isFinite(Date.parse(value));

const phases: readonly ActivityPhase[] = ["lobby", "voting", "answering", "roles", "clues", "discussion", "revealing", "completed", "abandoned"];
const statuses: readonly ActivityStatus[] = ["pending", "in_progress", "revealing", "completed", "abandoned"];
const games: readonly ActivityId[] = ["trivia", "would-you-rather", "impostor"];

/** A list where every item parses, or null. `null`/missing stays null so "not revealed yet" is kept apart from a bad list. */
function optList<T>(value: unknown, parse: (item: unknown) => T | null): T[] | null | undefined {
  if (value === null || value === undefined) return null;
  if (!Array.isArray(value)) return undefined;
  const items = value.map(parse);
  return items.every((item): item is T => item !== null) ? items : undefined;
}

function parsePlayer(body: unknown): ActivityPlayer | null {
  if (!isRecord(body)) return null;
  const { publicId, nickname, avatarId, score, submitted } = body;
  if (!str(publicId) || !str(nickname) || !str(avatarId) || !num(score) || typeof submitted !== "boolean") return null;
  return { publicId, nickname, avatarId, score, submitted };
}

function parseWouldYouRather(pub: Record<string, unknown>, priv: Record<string, unknown>): WouldYouRatherState | null {
  const { prompt, optionA, optionB, submittedCount, playerCount } = pub;
  const votesA = optNum(pub.votesA);
  const votesB = optNum(pub.votesB);
  const votes = optList(pub.votes, (item) =>
    isRecord(item) && str(item.publicId) && (item.vote === "a" || item.vote === "b") ? { publicId: item.publicId, vote: item.vote as "a" | "b" } : null,
  );
  const myVote = priv.vote === "a" || priv.vote === "b" ? priv.vote : priv.vote === null || priv.vote === undefined ? null : undefined;
  if (!str(prompt) || !str(optionA) || !str(optionB) || !num(submittedCount) || !num(playerCount)) return null;
  if (votesA === undefined || votesB === undefined || votes === undefined || myVote === undefined) return null;
  return { game: "would-you-rather", prompt, optionA, optionB, submittedCount, playerCount, votesA, votesB, votes, myVote };
}

function parseTrivia(pub: Record<string, unknown>, priv: Record<string, unknown>): TriviaState | null {
  const { prompt, options, submittedCount, playerCount } = pub;
  const correctIndex = optNum(pub.correctIndex);
  const answers = optList(pub.answers, (item) =>
    isRecord(item) && str(item.publicId) && num(item.optionIndex) && typeof item.correct === "boolean"
      ? { publicId: item.publicId, optionIndex: item.optionIndex, correct: item.correct }
      : null,
  );
  const leaderboard = optList(pub.leaderboard, (item) => (isRecord(item) && str(item.publicId) && num(item.score) ? { publicId: item.publicId, score: item.score } : null));
  const myAnswer = optNum(priv.optionIndex);
  if (!str(prompt) || !Array.isArray(options) || !options.every(str) || !num(submittedCount) || !num(playerCount)) return null;
  if (correctIndex === undefined || answers === undefined || leaderboard === undefined || myAnswer === undefined) return null;
  return { game: "trivia", prompt, options, submittedCount, playerCount, correctIndex, answers, leaderboard: leaderboard ?? [], myAnswer };
}

function parseImpostor(pub: Record<string, unknown>, priv: Record<string, unknown>): ImpostorState | null {
  const { category, submittedCount, playerCount } = pub;
  const clues = optList(pub.clues, (item) => (isRecord(item) && str(item.publicId) && str(item.clue) ? { publicId: item.publicId, clue: item.clue } : null));
  const votes = optList(pub.votes, (item) =>
    isRecord(item) && str(item.publicId) && str(item.targetPublicId) ? { publicId: item.publicId, targetPublicId: item.targetPublicId } : null,
  );
  const impostorPublicId = optStr(pub.impostorPublicId);
  const word = optStr(pub.word);
  const outcome = pub.outcome === "civilians" || pub.outcome === "impostor" ? pub.outcome : pub.outcome === null || pub.outcome === undefined ? null : undefined;
  const myRole = priv.role === "civilian" || priv.role === "impostor" ? priv.role : priv.role === null || priv.role === undefined ? null : undefined;
  const myWord = optStr(priv.word);
  const myClue = optStr(priv.clue);
  const myVote = optStr(priv.votePublicId);
  if (!str(category) || !num(submittedCount) || !num(playerCount)) return null;
  if ([clues, votes, impostorPublicId, word, outcome, myRole, myWord, myClue, myVote].includes(undefined)) return null;
  return {
    game: "impostor",
    category,
    submittedCount,
    playerCount,
    clues: clues ?? null,
    votes: votes ?? null,
    impostorPublicId: impostorPublicId ?? null,
    word: word ?? null,
    outcome: outcome ?? null,
    myRole: myRole ?? null,
    myWord: myWord ?? null,
    myClue: myClue ?? null,
    myVote: myVote ?? null,
  };
}

/** Reads the server's snapshot. Anything malformed is refused rather than shown half-right. */
export function parseActivitySnapshot(body: unknown): ActivitySnapshot | null {
  if (!isRecord(body)) return null;
  const { roomPublicId, activity, status, currentRound, phase, endsAt, players, publicState, privateState } = body;
  if (!str(roomPublicId) || !games.includes(activity as ActivityId) || !statuses.includes(status as ActivityStatus)) return null;
  if (!num(currentRound) || !phases.includes(phase as ActivityPhase)) return null;
  if (endsAt !== null && endsAt !== undefined && !isTimestamp(endsAt)) return null;
  const parsedPlayers = optList(players, parsePlayer);
  if (!parsedPlayers || !isRecord(publicState)) return null;
  if (privateState !== null && privateState !== undefined && !isRecord(privateState)) return null;
  const priv = isRecord(privateState) ? privateState : {};
  const game = activity as ActivityId;
  const state = game === "trivia" ? parseTrivia(publicState, priv) : game === "would-you-rather" ? parseWouldYouRather(publicState, priv) : parseImpostor(publicState, priv);
  if (!state) return null;
  return {
    roomPublicId,
    activity: game,
    status: status as ActivityStatus,
    round: currentRound,
    phase: phase as ActivityPhase,
    endsAt: str(endsAt) ? endsAt : null,
    players: parsedPlayers,
    state,
  };
}

function snapshotFrom(response: Response, body: unknown): ActivitySnapshot {
  if (!response.ok) throw failure(response.status, body);
  const snapshot = parseActivitySnapshot(body);
  if (!snapshot) throw new ActivityApiError("server", response.status);
  return snapshot;
}

const activityPath = (publicId: string) => `/api/rooms/${encodeURIComponent(publicId)}/activity`;

/** This room's game, or null when nobody has started one yet. */
export function fetchActivity(baseUrl: string, publicId: string, options: ApiOptions = {}): Promise<ActivitySnapshot | null> {
  return guard(async () => {
    const response = await send(`${baseUrl}${activityPath(publicId)}`, { method: "GET" }, options);
    const body = await readJson(response);
    // "Activity was not found." means no game yet; "Room was not found." means the room itself is gone.
    if (response.status === 404 && isRecord(body) && typeof body.title === "string" && /^Activity was not found/.test(body.title)) return null;
    return snapshotFrom(response, body);
  });
}

/**
 * Starts the game. In a matched room anyone can, and the game is already set. In other rooms only the host can,
 * and the first game picked stays the room's game.
 */
export function startActivity(baseUrl: string, publicId: string, input: { activity?: ActivityId; category?: number }, options: ApiOptions = {}): Promise<ActivitySnapshot> {
  return guard(async () => {
    const { response, body } = await sendProtected(
      baseUrl,
      `${activityPath(publicId)}/start`,
      { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(input) },
      options,
    );
    return snapshotFrom(response, body);
  });
}

export function submitActivity(baseUrl: string, publicId: string, action: ActivityAction, options: ApiOptions = {}): Promise<ActivitySnapshot> {
  return guard(async () => {
    const { response, body } = await sendProtected(
      baseUrl,
      `${activityPath(publicId)}/actions`,
      { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(action) },
      options,
    );
    return snapshotFrom(response, body);
  });
}

/** Trivia categories from the question source, for the host's picker. */
export function fetchTriviaCategories(baseUrl: string, options: ApiOptions = {}): Promise<TriviaCategory[]> {
  return guard(async () => {
    const response = await send(`${baseUrl}/api/trivia/categories`, { method: "GET" }, options);
    const body = await readJson(response);
    if (!response.ok) throw failure(response.status, body);
    const list = optList(body, (item) => (isRecord(item) && num(item.id) && str(item.name) ? { id: item.id, name: item.name } : null));
    if (!list) throw new ActivityApiError("server", response.status);
    return list;
  });
}
