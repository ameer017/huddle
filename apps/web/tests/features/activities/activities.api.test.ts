import { afterEach, describe, expect, it, vi } from "vitest";
import { fetchActivity, isActivityApiError, parseActivitySnapshot, startActivity, submitActivity } from "@/features/activities/activities.api";
import { resetCsrfToken } from "@/features/guest/guest.api";
import { buildActivityApi, buildActivitySnapshotJson, OWL } from "@tests/factories/activities.factory";
import { GUEST_API } from "@tests/factories/guest.factory";

afterEach(() => {
  vi.unstubAllGlobals();
  resetCsrfToken();
});

describe("parseActivitySnapshot", () => {
  it("reads a Would You Rather round with votes still hidden", () => {
    const snapshot = parseActivitySnapshot(buildActivitySnapshotJson());
    expect(snapshot).toMatchObject({ activity: "would-you-rather", round: 1, phase: "voting" });
    expect(snapshot?.state).toMatchObject({ game: "would-you-rather", optionA: "fly", votesA: null, votes: null, myVote: null });
  });

  it("reads a revealed vote and your own pick", () => {
    const snapshot = parseActivitySnapshot(
      buildActivitySnapshotJson({
        phase: "revealing",
        publicState: { votesA: 1, votesB: 1, votes: [{ publicId: "gst_test", vote: "a" }, { publicId: OWL.publicId, vote: "b" }] },
        privateState: { vote: "a" },
      }),
    );
    expect(snapshot?.state).toMatchObject({ votesA: 1, votesB: 1, myVote: "a" });
  });

  it("knows nothing about the right Trivia answer until the reveal", () => {
    const snapshot = parseActivitySnapshot(buildActivitySnapshotJson({ activity: "trivia" }));
    expect(snapshot?.state).toMatchObject({ game: "trivia", correctIndex: null, answers: null, myAnswer: null });
  });

  it("only ever has your own impostor role", () => {
    const civilian = parseActivitySnapshot(buildActivitySnapshotJson({ activity: "impostor", privateState: { role: "civilian", word: "Pizza", clue: null, votePublicId: null } }));
    expect(civilian?.state).toMatchObject({ myRole: "civilian", myWord: "Pizza", impostorPublicId: null, word: null });
    const impostor = parseActivitySnapshot(buildActivitySnapshotJson({ activity: "impostor", privateState: { role: "impostor", word: null, clue: null, votePublicId: null } }));
    expect(impostor?.state).toMatchObject({ myRole: "impostor", myWord: null });
  });

  it("refuses malformed games instead of showing them half-right", () => {
    expect(parseActivitySnapshot(buildActivitySnapshotJson({ phase: "dancing" }))).toBeNull();
    expect(parseActivitySnapshot(buildActivitySnapshotJson({ publicState: { optionA: 4 } }))).toBeNull();
    expect(parseActivitySnapshot(buildActivitySnapshotJson({ players: [{ publicId: "x" }] }))).toBeNull();
    expect(parseActivitySnapshot("nope")).toBeNull();
  });
});

describe("activity requests", () => {
  it("treats a room with no game yet as null, not an error", async () => {
    vi.stubGlobal("fetch", buildActivityApi({ activity: null }));
    await expect(fetchActivity(GUEST_API, "room_late")).resolves.toBeNull();
  });

  it("sends actions with the security token and returns the new game", async () => {
    const after = buildActivitySnapshotJson({ privateState: { vote: "b" } });
    const fetchMock = buildActivityApi({ afterAction: after });
    vi.stubGlobal("fetch", fetchMock);
    const snapshot = await submitActivity(GUEST_API, "room_late", { vote: "b" });
    expect(snapshot.state).toMatchObject({ myVote: "b" });
    const call = fetchMock.mock.calls.find(([input]) => String(input).endsWith("/activity/actions"));
    expect(JSON.parse(String(call?.[1]?.body))).toEqual({ vote: "b" });
  });

  it.each([
    [409, "Activity has already started.", "started"],
    [409, "Not enough players to start.", "notEnough"],
    [400, "Clue must be one word.", "clueOneWord"],
    [400, "You cannot vote for yourself.", "selfVote"],
    [400, "Trivia is not accepting answers.", "closed"],
  ] as const)("names a %s %s refusal as %s", async (status, title, kind) => {
    vi.stubGlobal("fetch", buildActivityApi({ actionError: { status, title } }));
    const error = await submitActivity(GUEST_API, "room_late", { clue: "two words" }).catch((caught: unknown) => caught);
    expect(isActivityApiError(error, kind)).toBe(true);
  });

  it("only lets the host start a game in an ordinary room", async () => {
    vi.stubGlobal("fetch", buildActivityApi({ actionError: { status: 403, title: "Forbidden" } }));
    const error = await startActivity(GUEST_API, "room_late", { activity: "trivia" }).catch((caught: unknown) => caught);
    expect(isActivityApiError(error, "forbidden")).toBe(true);
  });
});
