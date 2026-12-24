import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import LobbyPage from "@/app/(app)/lobby/page";
import { guestKeys } from "@/features/guest/guest.queries";
import { buildGuestProfile, GUEST_API } from "@tests/factories/guest.factory";
import { buildRoomsApiFactory, buildRoomSummary } from "@tests/factories/rooms.factory";
import { createTestQueryClient } from "@tests/support/query.client";
import { renderWithProviders } from "@tests/support/render.providers";

vi.mock("next/navigation", () => ({ usePathname: () => "/lobby" }));

// No rooms are open unless a test opens some.
beforeEach(() => vi.stubGlobal("fetch", buildRoomsApiFactory({ rooms: [] })));
afterEach(() => vi.unstubAllGlobals());

/** The lobby with an onboarded guest already in the cache, as the guest gate leaves it. */
async function render({ joined }: { joined?: string } = {}) {
  const queryClient = createTestQueryClient();
  queryClient.setQueryData(guestKeys.session(GUEST_API), buildGuestProfile({ nickname: "Calm Otter", avatarId: "fox" }));
  return renderWithProviders(await LobbyPage({ searchParams: Promise.resolve({ joined }) }), { queryClient });
}

describe("Lobby", () => {
  it("shows honest empty states instead of people or rooms", async () => {
    await render();
    expect(screen.getByRole("heading", { name: "People online" })).toBeInTheDocument();
    expect(screen.getByText("Nobody's showing here yet")).toBeInTheDocument();
    expect(await screen.findByText("No rooms are open right now")).toBeInTheDocument();
  });

  it("says so when rooms can't load, with Try again, instead of the empty state", async () => {
    const user = userEvent.setup();
    let fail = true;
    const rooms = buildRoomsApiFactory({ rooms: [buildRoomSummary()] });
    vi.stubGlobal("fetch", vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => (fail && new URL(String(input)).pathname === "/api/rooms" ? new Response("{}", { status: 500 }) : rooms(input, init))));
    await render();
    expect(await screen.findByRole("alert")).toHaveTextContent("Couldn't load rooms");
    expect(screen.queryByText("No rooms are open right now")).not.toBeInTheDocument();
    fail = false;
    await user.click(screen.getByRole("button", { name: "Try again" }));
    expect(await screen.findByRole("link", { name: /Late night chat/ })).toBeInTheDocument();
  });

  it("shows real open rooms from the API, with their seats", async () => {
    vi.stubGlobal("fetch", buildRoomsApiFactory({ rooms: [buildRoomSummary()] }));
    await render();
    const room = await screen.findByRole("link", { name: /Late night chat/ });
    expect(room).toHaveAttribute("href", "/rooms/room_late");
    expect(room).toHaveTextContent("3/12 here");
  });

  it("never renders invented online or room counts", async () => {
    const { container } = await render();
    const text = container.textContent ?? "";
    expect(text).not.toMatch(/\d+\s*(online|people|players|open|rooms?|members)\b/i);
  });

  it("lets you pick a Quick Match activity but does not pretend to queue", async () => {
    await render();
    const impostor = screen.getByRole("radio", { name: "Find the Impostor" });
    await userEvent.click(impostor);
    expect(impostor).toHaveAttribute("aria-checked", "true");
    expect(screen.getByRole("radio", { name: "Trivia Battle" })).toHaveAttribute("aria-checked", "false");
    const findMatch = screen.getByRole("button", { name: /find a match/i });
    expect(findMatch).toHaveAttribute("aria-disabled", "true");
    expect(findMatch).toHaveAccessibleDescription("Matchmaking opens in an upcoming release.");
  });

  it("lists the three MVP activities", async () => {
    await render();
    for (const title of ["Trivia Battle", "Would You Rather", "Find the Impostor"]) {
      expect(screen.getByRole("heading", { name: title })).toBeInTheDocument();
    }
  });

  it("greets the guest by their real nickname", async () => {
    await render();
    expect(screen.getByText("Welcome, Calm Otter")).toBeInTheDocument();
    expect(screen.queryByRole("status")).not.toBeInTheDocument();
  });

  it("confirms the guest is in, once, right after onboarding", async () => {
    await render({ joined: "1" });
    expect(screen.getByRole("status")).toHaveTextContent("You're in.");
    await userEvent.click(screen.getByRole("button", { name: "Dismiss" }));
    expect(screen.queryByRole("status")).not.toBeInTheDocument();
  });
});
