import { act, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { resetCsrfToken } from "@/features/guest/guest.api";
import { guestKeys } from "@/features/guest/guest.queries";
import { resetInvites } from "@/features/rooms/rooms.invites";
import { RoomScreen } from "@/features/rooms/rooms.view";
import { BEAR, buildActivityApi, buildActivityPlayerJson, buildActivitySnapshotJson, buildGameRoomSnapshot, CAT, OWL } from "@tests/factories/activities.factory";
import { buildGuestProfile, GUEST_API } from "@tests/factories/guest.factory";
import { buildFakeConnection } from "@tests/factories/rooms.factory";
import { createTestQueryClient } from "@tests/support/query.client";
import { renderWithProviders } from "@tests/support/render.providers";

const router = vi.hoisted(() => ({ push: vi.fn(), replace: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => router, usePathname: () => "/rooms/room_late" }));

afterEach(() => {
  vi.unstubAllGlobals();
  resetCsrfToken();
  resetInvites();
});

type Json = Record<string, unknown> | null;

function renderGame({
  activity = buildActivitySnapshotJson() as Json,
  afterAction = null as Json,
  actionError = null as { status: number; title: string } | null,
  room = buildGameRoomSnapshot(),
  joinActivity = undefined as (() => unknown) | undefined,
} = {}) {
  const fetchMock = buildActivityApi({ activity, afterAction, actionError });
  vi.stubGlobal("fetch", fetchMock);
  const chat = buildFakeConnection({ snapshot: room });
  const game = buildFakeConnection({ handlers: { JoinActivity: joinActivity ?? (() => (activity ? activity : Promise.reject(new Error("Activity was not found.")))) } });
  const queryClient = createTestQueryClient();
  queryClient.setQueryData(guestKeys.session(GUEST_API), buildGuestProfile());
  renderWithProviders(<RoomScreen publicId="room_late" connect={chat.connect} connectActivity={game.connect} />, { queryClient });
  const posted = (path: string) =>
    fetchMock.mock.calls.filter(([input, init]) => new URL(String(input)).pathname === `/api/rooms/room_late/activity${path}` && init?.method === "POST").map(([, init]) => JSON.parse(String(init?.body)));
  return { fetchMock, chat, game, posted };
}

describe("a game in the room", { timeout: 15_000 }, () => {
  it("offers the host a game picker when the room hasn't played yet", async () => {
    const user = userEvent.setup();
    const { posted } = renderGame({ activity: null, afterAction: buildActivitySnapshotJson({ activity: "trivia" }), room: buildGameRoomSnapshot({ host: true }) });
    await user.click(await screen.findByRole("button", { name: "Start a game" }));
    const sheet = await screen.findByRole("dialog");
    await user.click(within(sheet).getByRole("radio", { name: /Trivia Battle/ }));
    await user.click(within(sheet).getByRole("button", { name: "Start" }));
    await waitFor(() => expect(posted("/start")).toEqual([{ activity: "trivia" }]));
    expect(await screen.findByRole("heading", { name: "What is the largest planet?" })).toBeInTheDocument();
  });

  it("tells guests the host picks, with no start button", async () => {
    renderGame({ activity: null });
    expect(await screen.findByText("The host picks the game")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Start a game" })).not.toBeInTheDocument();
  });

  it("lets anyone in a matched room start once there are enough players", async () => {
    const user = userEvent.setup();
    const pending = buildActivitySnapshotJson({ status: "pending", phase: "lobby", endsAt: null });
    const { posted } = renderGame({ activity: pending, afterAction: buildActivitySnapshotJson(), room: buildGameRoomSnapshot({ type: "matched" }) });
    await user.click(await screen.findByRole("button", { name: "Start the game" }));
    await waitFor(() => expect(posted("/start")).toEqual([{}]));
    expect(await screen.findByRole("button", { name: /fly/ })).toBeInTheDocument();
  });

  it("holds Start until enough players are here", async () => {
    const pending = buildActivitySnapshotJson({ activity: "impostor", status: "pending", phase: "lobby", endsAt: null, players: [buildActivityPlayerJson(), OWL] });
    renderGame({ activity: pending, room: buildGameRoomSnapshot({ type: "matched" }) });
    expect(await screen.findByText("Need more players")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Waiting for more people…" })).toHaveAttribute("aria-disabled", "true");
  });

  it("sends a Would You Rather vote and shows the split the server reveals", async () => {
    const user = userEvent.setup();
    const { posted, game } = renderGame({ afterAction: buildActivitySnapshotJson({ privateState: { vote: "a" }, publicState: { submittedCount: 1 } }) });
    await user.click(await screen.findByRole("button", { name: /fly/ }));
    await waitFor(() => expect(posted("/actions")).toEqual([{ vote: "a" }]));
    expect(await screen.findByText("Locked in. Waiting for the others…")).toBeInTheDocument();

    act(() =>
      game.emit(
        "ActivityState",
        buildActivitySnapshotJson({
          phase: "revealing",
          players: [buildActivityPlayerJson({ submitted: true }), { ...OWL, submitted: true }],
          publicState: { submittedCount: 2, votesA: 1, votesB: 1, votes: [{ publicId: "gst_test", vote: "a" }, { publicId: "gst_owl", vote: "b" }] },
          privateState: { vote: "a" },
        }),
      ),
    );
    expect(await screen.findAllByText("50%")).toHaveLength(2);
    expect(screen.getByRole("button", { name: /fly/ })).toHaveAttribute("aria-pressed", "true");
  });

  it("makes chat the main thing during talk time, with no voting", async () => {
    renderGame({
      activity: buildActivitySnapshotJson({ phase: "discussion", publicState: { votesA: 2, votesB: 0, votes: [] }, privateState: { vote: "a" } }),
    });
    expect(await screen.findByText("Talk it over")).toBeInTheDocument();
    expect(screen.getByRole("textbox", { name: /message/i })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /fly/ })).toHaveAttribute("aria-disabled", "true");
  });

  it("shows the right Trivia answer only once the server reveals it", async () => {
    const answering = buildActivitySnapshotJson({ activity: "trivia", privateState: { optionIndex: 0 } });
    const { game } = renderGame({ activity: answering });
    expect(await screen.findByText("Locked in. Waiting for the others…")).toBeInTheDocument();
    expect(screen.queryByRole("img", { name: "Right answer" })).not.toBeInTheDocument();

    act(() =>
      game.emit(
        "ActivityState",
        buildActivitySnapshotJson({
          activity: "trivia",
          phase: "revealing",
          publicState: {
            correctIndex: 1,
            answers: [{ publicId: "gst_test", optionIndex: 0, correct: false, awarded: 0 }, { publicId: "gst_owl", optionIndex: 1, correct: true, awarded: 0 }],
            leaderboard: [{ publicId: "gst_owl", score: 920 }, { publicId: "gst_test", score: 0 }],
          },
          privateState: { optionIndex: 0 },
        }),
      ),
    );
    expect(await screen.findByText("Not this time.")).toBeInTheDocument();
    expect(within(screen.getByRole("radio", { name: /Jupiter/ })).getByRole("img", { name: "Right answer" })).toBeInTheDocument();
    expect(screen.getByRole("region", { name: "Leaderboard" })).toHaveTextContent("920 pts");
  });

  it("keeps the impostor card hidden until you look", async () => {
    const user = userEvent.setup();
    renderGame({ activity: buildActivitySnapshotJson({ activity: "impostor", privateState: { role: "civilian", word: "Pizza", clue: null, votePublicId: null } }) });
    expect(await screen.findByText("Tap to look")).toBeInTheDocument();
    expect(screen.queryByText("Pizza")).not.toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Show my card" }));
    expect(screen.getByText("Pizza")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Hide it" }));
    expect(screen.queryByText("Pizza")).not.toBeInTheDocument();
  });

  it("checks a clue is one word before sending it", async () => {
    const user = userEvent.setup();
    const clues = buildActivitySnapshotJson({ activity: "impostor", phase: "clues", privateState: { role: "civilian", word: "Pizza", clue: null, votePublicId: null } });
    const { posted } = renderGame({ activity: clues, afterAction: { ...clues, privateState: { role: "civilian", word: "Pizza", clue: "cheesy", votePublicId: null } } });
    const input = await screen.findByRole("textbox", { name: "Your clue" });
    await user.type(input, "deep dish");
    await user.click(screen.getByRole("button", { name: "Send clue" }));
    expect(screen.getByRole("alert")).toHaveTextContent("Just one word, no spaces.");
    expect(posted("/actions")).toEqual([]);

    await user.clear(input);
    await user.type(input, "cheesy");
    await user.click(screen.getByRole("button", { name: "Send clue" }));
    await waitFor(() => expect(posted("/actions")).toEqual([{ clue: "cheesy" }]));
    expect(await screen.findByText("Your clue: cheesy. Waiting for the others…")).toBeInTheDocument();
  });

  it("won't let you vote for yourself", async () => {
    const user = userEvent.setup();
    const voting = buildActivitySnapshotJson({
      activity: "impostor",
      phase: "voting",
      publicState: { clues: [{ publicId: "gst_test", clue: "cheesy" }, { publicId: "gst_owl", clue: "round" }] },
      privateState: { role: "civilian", word: "Pizza", clue: "cheesy", votePublicId: null },
    });
    const { posted } = renderGame({ activity: voting, afterAction: voting });
    await user.click(await screen.findByRole("radio", { name: /You/ }));
    expect(screen.getByRole("button", { name: "Pick someone to vote" })).toHaveAttribute("aria-disabled", "true");
    await user.click(screen.getByRole("radio", { name: /Night Owl/ }));
    await user.click(screen.getByRole("button", { name: "Vote for Night Owl" }));
    await waitFor(() => expect(posted("/actions")).toEqual([{ targetPublicId: "gst_owl" }]));
  });

  it("unmasks the impostor from the server's result", async () => {
    renderGame({
      activity: buildActivitySnapshotJson({
        activity: "impostor",
        phase: "revealing",
        publicState: {
          impostorPublicId: "gst_owl",
          word: "Pizza",
          outcome: "civilians",
          votes: [BEAR, CAT, buildActivityPlayerJson()].map((voter) => ({ publicId: voter.publicId, targetPublicId: "gst_owl" })),
        },
        privateState: { role: "civilian", word: "Pizza", clue: "cheesy", votePublicId: "gst_owl" },
      }),
    });
    expect(await screen.findByRole("heading", { name: "Caught! It was Night Owl" })).toBeInTheDocument();
    expect(screen.getByText("The word was Pizza.")).toBeInTheDocument();
  });

  it("shows the final scores, then goes back to chatting", async () => {
    const user = userEvent.setup();
    renderGame({
      activity: buildActivitySnapshotJson({
        activity: "trivia",
        status: "completed",
        phase: "completed",
        currentRound: 5,
        endsAt: null,
        players: [buildActivityPlayerJson({ score: 1200 }), { ...OWL, score: 3400 }],
      }),
    });
    expect(await screen.findByRole("heading", { name: "Night Owl wins!" })).toBeInTheDocument();
    expect(screen.getByRole("list", { name: "Final scores" })).toHaveTextContent("3400");
    await user.click(screen.getByRole("button", { name: "Back to chatting" }));
    expect(screen.queryByRole("heading", { name: "Night Owl wins!" })).not.toBeInTheDocument();
    expect(screen.getByText("Trivia Battle is this room's game")).toBeInTheDocument();
  });

  it("explains a game that stopped early", async () => {
    renderGame({ activity: buildActivitySnapshotJson({ status: "abandoned", phase: "abandoned", endsAt: null }) });
    expect(await screen.findByRole("heading", { name: "The game stopped early" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Play again" })).not.toBeInTheDocument();
    expect(screen.getByText("The host starts the next game.")).toBeInTheDocument();
  });

  it("lets the room start a new game after one stopped early", async () => {
    const user = userEvent.setup();
    const { posted } = renderGame({
      activity: buildActivitySnapshotJson({ status: "abandoned", phase: "abandoned", endsAt: null }),
      afterAction: buildActivitySnapshotJson(),
      room: buildGameRoomSnapshot({ type: "matched" }),
    });
    await user.click(await screen.findByRole("button", { name: "Play again" }));
    await waitFor(() => expect(posted("/start")).toEqual([{ activity: "would-you-rather" }]));
    expect(await screen.findByRole("button", { name: /fly/ })).toBeInTheDocument();
  });

  it("tries joining the live game again after a failed try", async () => {
    let tries = 0;
    const activity = buildActivitySnapshotJson();
    const { game } = renderGame({
      activity,
      joinActivity: () => {
        tries += 1;
        return tries === 1 ? Promise.reject(new Error("Hub hiccup")) : activity;
      },
    });
    await screen.findByRole("button", { name: /fly/ });
    await waitFor(() => expect(game.invoke.mock.calls.filter(([method]) => method === "JoinActivity").length).toBe(2), { timeout: 6_000 });
  });

  it("holds chat while Trivia answers are open, so nobody gives the answer away", async () => {
    const user = userEvent.setup();
    const { chat } = renderGame({ activity: buildActivitySnapshotJson({ activity: "trivia" }) });
    await screen.findByRole("heading", { name: "What is the largest planet?" });
    const box = screen.getByRole("textbox", { name: /message/i });
    expect(screen.getByText("Chat opens again once the answer is revealed.")).toBeInTheDocument();
    await user.type(box, "Jupiter{Enter}");
    expect(chat.invoke).not.toHaveBeenCalledWith("SendMessage", expect.anything(), expect.anything());
    expect(screen.getByRole("button", { name: "Send" })).toHaveAttribute("aria-disabled", "true");
  });

  it("rejoins the game and reloads it after reconnecting", async () => {
    const { game, fetchMock } = renderGame();
    await screen.findByRole("button", { name: /fly/ });
    await waitFor(() => expect(game.invoke).toHaveBeenCalledWith("JoinActivity", "room_late"));
    const gets = () => fetchMock.mock.calls.filter(([input, init]) => String(input).endsWith("/activity") && (init?.method ?? "GET") === "GET").length;
    const before = gets();
    act(() => game.drop());
    act(() => game.restore());
    await waitFor(() => expect(game.invoke.mock.calls.filter(([method]) => method === "JoinActivity").length).toBe(2));
    await waitFor(() => expect(gets()).toBeGreaterThan(before));
  });

  it("explains a refused answer", async () => {
    const user = userEvent.setup();
    renderGame({ actionError: { status: 400, title: "Would You Rather is not accepting votes." } });
    await user.click(await screen.findByRole("button", { name: /fly/ }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Time's up for this one.");
  });
});
