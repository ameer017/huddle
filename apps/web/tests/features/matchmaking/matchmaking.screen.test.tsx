import { act, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { resetCsrfToken } from "@/features/guest/guest.api";
import { guestKeys } from "@/features/guest/guest.queries";
import type { MatchTicket } from "@/features/matchmaking/matchmaking.api";
import { matchKeys } from "@/features/matchmaking/matchmaking.queries";
import { FOUND_DELAY_MS, MatchScreen } from "@/features/matchmaking/matchmaking.screen";
import { buildGuestProfile, GUEST_API } from "@tests/factories/guest.factory";
import { buildMatchedTicket, buildMatchmakingApi, buildMatchTicket, callsTo } from "@tests/factories/matchmaking.factory";
import { buildFakeConnection } from "@tests/factories/rooms.factory";
import { createTestQueryClient } from "@tests/support/query.client";
import { renderWithProviders } from "@tests/support/render.providers";

const router = vi.hoisted(() => ({ push: vi.fn(), replace: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => router, usePathname: () => "/match" }));

let api = buildMatchmakingApi();
afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
  router.push.mockReset();
  resetCsrfToken();
});

function render({ current = buildMatchTicket() as MatchTicket | null, fresh = false, startStatus = 200, declineStatus = 204 } = {}) {
  api = buildMatchmakingApi({ current, startStatus, declineStatus });
  vi.stubGlobal("fetch", api);
  const fake = buildFakeConnection();
  const queryClient = createTestQueryClient();
  queryClient.setQueryData(guestKeys.session(GUEST_API), buildGuestProfile());
  if (current) queryClient.setQueryData(matchKeys.current(GUEST_API), current);
  renderWithProviders(<MatchScreen fresh={fresh} connect={fake.connect} />, { queryClient });
  return fake;
}

describe("MatchScreen", () => {
  beforeEach(() => resetCsrfToken());

  it("holds your seat while it looks for people, and only claims game and language matching", async () => {
    const fake = render({ fresh: true });
    expect(screen.getByRole("heading", { name: "Need more players" })).toBeInTheDocument();
    expect(screen.getByText("1 of 8 seats filled. Stay here so we can seat everyone.")).toBeInTheDocument();
    expect(screen.getAllByText("Matched on game and language only. No profiles, no guessing what you're like.").length).toBeGreaterThan(0);
    expect(screen.getByRole("list", { name: "Progress" })).toBeInTheDocument();
    await waitFor(() => expect(fake.connect).toHaveBeenCalledWith(GUEST_API, "csrf-test-token"));
    expect(screen.queryByText(/Welcome back/)).not.toBeInTheDocument();
  });

  it("says it picked up an existing search after a refresh", () => {
    render();
    expect(screen.getByText("Welcome back. Same search, same place in the queue.")).toBeInTheDocument();
  });

  it("shows the other waiter and asks for more players when two people are queued for a larger table", () => {
    render({
      current: buildMatchTicket({
        activity: "impostor",
        mode: "custom",
        preferredGroupSize: 4,
        language: "en",
        waiting: [
          { publicId: "gst_test", nickname: "Calm Otter", avatarId: "fox" },
          { publicId: "gst_owl", nickname: "Night Owl", avatarId: "owl" },
        ],
      }),
    });
    expect(screen.getByRole("heading", { name: "Need more players" })).toBeInTheDocument();
    expect(screen.getByText("2 of 4 seats filled. Stay here so we can seat everyone.")).toBeInTheDocument();
  });

  it("keeps asking for more players while two people wait at a larger table", () => {
    render({
      current: buildMatchTicket({
        startedSecondsAgo: 25,
        waiting: [
          { publicId: "gst_test", nickname: "Calm Otter", avatarId: "fox" },
          { publicId: "gst_owl", nickname: "Night Owl", avatarId: "owl" },
        ],
      }),
    });
    expect(screen.getByRole("heading", { name: "Need more players" })).toBeInTheDocument();
    expect(screen.getByText("2 of 8 seats filled. Stay here so we can seat everyone.")).toBeInTheDocument();
  });

  it("opens up to smaller groups after 20 seconds once the table is full", () => {
    render({
      current: buildMatchTicket({
        startedSecondsAgo: 25,
        waiting: Array.from({ length: 8 }, (_, index) => ({
          publicId: index === 0 ? "gst_test" : `gst_wait_${index}`,
          nickname: index === 0 ? "Calm Otter" : `Waiter ${index}`,
          avatarId: "fox",
        })),
      }),
    });
    expect(screen.getByRole("heading", { name: "Opening up to smaller groups" })).toBeInTheDocument();
    expect(screen.getByText("Nobody's filled a full table yet, so any group of 2 or more works now.")).toBeInTheDocument();
  });

  it("shows the custom size and language it's searching for", () => {
    render({ current: buildMatchTicket({ mode: "custom", activity: "impostor", preferredGroupSize: 6, language: "fr" }) });
    expect(screen.getByText("Custom match")).toBeInTheDocument();
    expect(screen.getAllByText("6 players · Français").length).toBeGreaterThan(0);
  });

  it("goes into the matched room when a group forms", async () => {
    const fake = render({ fresh: true });
    await waitFor(() => expect(fake.connect).toHaveBeenCalled());
    act(() => fake.emit("MatchFound", buildMatchedTicket()));
    expect(await screen.findByRole("heading", { name: "You're in!" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Go to the room" })).toHaveAttribute("href", "/rooms/room_match");
    await waitFor(() => expect(router.push).toHaveBeenCalledWith("/rooms/room_match"), { timeout: FOUND_DELAY_MS + 1_000 });
  });

  it("lets you turn down a match instead", async () => {
    const user = userEvent.setup();
    render({ current: buildMatchedTicket() });
    await user.click(screen.getByRole("button", { name: "Not this time" }));
    await waitFor(() => expect(router.push).toHaveBeenCalledWith("/lobby"));
    expect(callsTo(api, "/api/matchmaking/tickets/current/decline")).toHaveLength(1);
    expect(router.push).not.toHaveBeenCalledWith("/rooms/room_match");
  });

  it("stays put and says so when turning down a match fails", async () => {
    const user = userEvent.setup();
    render({ current: buildMatchedTicket(), declineStatus: 503 });
    await user.click(screen.getByRole("button", { name: "Not this time" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Couldn't turn down the match. Try again, or go to the room.");
    expect(router.push).not.toHaveBeenCalled();
    expect(screen.getByRole("button", { name: "Not this time" })).toBeEnabled();
    expect(screen.getByRole("link", { name: "Go to the room" })).toBeInTheDocument();
  });

  it("leaves the queue and goes back to Discover", async () => {
    const user = userEvent.setup();
    render({ fresh: true });
    await user.click(screen.getByRole("button", { name: "Leave the queue" }));
    await waitFor(() => expect(router.push).toHaveBeenCalledWith("/lobby"));
    expect(callsTo(api, "/api/matchmaking/tickets/current").some((call) => call.method === "DELETE")).toBe(true);
  });

  it("says nobody turned up when the 2 minutes run out, and can search again", async () => {
    const user = userEvent.setup();
    const fake = render({ fresh: true });
    await waitFor(() => expect(fake.connect).toHaveBeenCalled());
    act(() => fake.emit("TicketChanged", buildMatchTicket({ status: "expired", startedSecondsAgo: 120 })));
    expect(await screen.findByRole("heading", { name: "Nobody turned up this time" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Start a room" })).toHaveAttribute("href", "/rooms");
    await user.click(screen.getByRole("button", { name: "Search again" }));
    expect(await screen.findByRole("heading", { name: "Need more players" })).toBeInTheDocument();
    expect(callsTo(api, "/api/matchmaking/quick")[0]?.body).toEqual({ activity: "trivia" });
    expect(screen.queryByText(/Welcome back/)).not.toBeInTheDocument();
  });

  it("says the search stopped when the place was let go early", async () => {
    const fake = render({ fresh: true });
    await waitFor(() => expect(fake.connect).toHaveBeenCalled());
    act(() => fake.emit("TicketChanged", null));
    expect(await screen.findByRole("heading", { name: "Your search stopped" })).toBeInTheDocument();
  });

  it("warns while the live connection comes back", async () => {
    const fake = render({ fresh: true });
    await waitFor(() => expect(fake.connect).toHaveBeenCalled());
    act(() => fake.drop());
    expect(await screen.findByText("Reconnecting… your place is held for 15 seconds.")).toBeInTheDocument();
    act(() => fake.restore());
    await waitFor(() => expect(screen.queryByText(/Reconnecting/)).not.toBeInTheDocument());
  });

  it("asks you to wait after too many searches", async () => {
    const user = userEvent.setup();
    render({ current: buildMatchTicket({ status: "expired" }), startStatus: 429 });
    await user.click(screen.getByRole("button", { name: "Search again" }));
    expect(await screen.findByRole("heading", { name: "Easy there" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /Search again in 0:1\d|Search again in 0:0\d/ })).toBeDisabled();
  });

  it("says when matchmaking is down and nothing was queued", async () => {
    const user = userEvent.setup();
    render({ current: buildMatchTicket({ status: "expired" }), startStatus: 503 });
    await user.click(screen.getByRole("button", { name: "Search again" }));
    expect(await screen.findByRole("heading", { name: "Matchmaking is taking a break" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Try again" })).toBeInTheDocument();
  });

  it("says when there's no search to show", async () => {
    render({ current: null });
    expect(await screen.findByRole("heading", { name: "You're not searching right now" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Pick another game" })).toHaveAttribute("href", "/lobby");
  });
});
