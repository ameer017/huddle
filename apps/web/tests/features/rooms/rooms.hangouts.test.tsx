import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { resetCsrfToken } from "@/features/guest/guest.api";
import { guestKeys } from "@/features/guest/guest.queries";
import { HangoutsScreen } from "@/features/rooms/rooms.hangouts";
import { inviteToken, resetInvites } from "@/features/rooms/rooms.invites";
import { buildGuestProfile, CSRF_TOKEN, GUEST_API } from "@tests/factories/guest.factory";
import { buildJsonResponse, buildNetworkFailure } from "@tests/factories/http.factory";
import { buildRoomsApiFactory, buildRoomSummary } from "@tests/factories/rooms.factory";
import { createTestQueryClient } from "@tests/support/query.client";
import { renderWithProviders } from "@tests/support/render.providers";


const router = vi.hoisted(() => ({ push: vi.fn(), replace: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => router, usePathname: () => "/rooms" }));

beforeEach(() => {
  localStorage.clear();
  sessionStorage.clear();
});
afterEach(() => {
  vi.unstubAllGlobals();
  router.push.mockReset();
  resetCsrfToken();
  resetInvites();
});

function renderHangouts() {
  const queryClient = createTestQueryClient();
  queryClient.setQueryData(guestKeys.session(GUEST_API), buildGuestProfile());
  renderWithProviders(<HangoutsScreen />, { queryClient });
}

describe("HangoutsScreen", () => {
  it("lists open rooms with their seats and lets a guest join", async () => {
    const user = userEvent.setup();
    vi.stubGlobal("fetch", buildRoomsApiFactory({ rooms: [buildRoomSummary(), buildRoomSummary({ publicId: "room_books", title: "Book nerds unite", capacity: 8, occupancy: 8 })] }));
    renderHangouts();

    const late = (await screen.findByRole("heading", { name: "Late night chat" })).closest("li")!;
    expect(within(late).getByRole("img", { name: "Seats taken: 3 of 12" })).toBeInTheDocument();
    const books = screen.getByRole("heading", { name: "Book nerds unite" }).closest("li")!;
    expect(within(books).getByText("Full")).toBeInTheDocument();
    expect(within(books).queryByRole("button", { name: "Join" })).not.toBeInTheDocument();

    await user.click(within(late).getByRole("button", { name: "Join" }));
    await waitFor(() => expect(router.push).toHaveBeenCalledWith("/rooms/room_late"));
  });

  it("shows an empty state, never made-up rooms", async () => {
    vi.stubGlobal("fetch", buildRoomsApiFactory({ rooms: [] }));
    renderHangouts();
    expect(await screen.findByText("No rooms open yet")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Join" })).not.toBeInTheDocument();
  });

  it("says so when the rooms can't be loaded, and tries again", async () => {
    const user = userEvent.setup();
    vi.stubGlobal("fetch", vi.fn(buildNetworkFailure()));
    renderHangouts();
    // The list tries once more before it gives up, so this takes about a second.
    expect(await screen.findByText("Couldn't load rooms", undefined, { timeout: 3_000 })).toBeInTheDocument();
    vi.stubGlobal("fetch", buildRoomsApiFactory());
    await user.click(screen.getAllByRole("button", { name: "Try again" }).at(-1)!);
    expect(await screen.findByRole("heading", { name: "Late night chat" })).toBeInTheDocument();
  });

  it("lists rooms the guest is already in, including private ones, and opens them without joining again", async () => {
    const user = userEvent.setup();
    const fetchImpl = buildRoomsApiFactory({
      rooms: [buildRoomSummary(), buildRoomSummary({ publicId: "room_books", title: "Book nerds unite" })],
      mine: [
        buildRoomSummary({ publicId: "room_secret", title: "Puzzle club", type: "private", capacity: 8, occupancy: 2 }),
        buildRoomSummary(),
      ],
    });
    vi.stubGlobal("fetch", fetchImpl);
    renderHangouts();

    const yours = await screen.findByRole("heading", { name: "Your rooms" });
    const section = yours.closest("section")!;
    expect(within(section).getByRole("heading", { name: /Puzzle club/ })).toBeInTheDocument();
    expect(within(section).getByText("Private")).toBeInTheDocument();
    expect(within(section).getByRole("heading", { name: "Late night chat" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Open now" }).closest("section")).not.toHaveTextContent("Late night chat");
    expect(screen.getByRole("heading", { name: "Book nerds unite" })).toBeInTheDocument();

    await user.click(within(section).getAllByRole("button", { name: "Open" })[0]!);
    expect(router.push).toHaveBeenCalledWith("/rooms/room_secret");
    expect(fetchImpl.mock.calls.some(([input, init]) => (init?.method ?? "GET") === "POST" && String(input).includes("/join"))).toBe(false);
  });

  it("makes a private room and hands out its invite, kept in memory only", async () => {
    const user = userEvent.setup();
    const fetchImpl = vi.fn(async (input: RequestInfo | URL, init: RequestInit = {}) => {
      const url = new URL(String(input));
      if (url.pathname === "/api/guest/csrf") return buildJsonResponse(200, { token: CSRF_TOKEN });
      if (init.method === "POST" && url.pathname === "/api/rooms") {
        const body = JSON.parse(String(init.body)) as { title: string; type: string; capacity: number };
        return buildJsonResponse(201, { ...buildRoomSummary({ publicId: "room_secret", title: body.title, type: "private", capacity: body.capacity, occupancy: 1 }), invitationToken: "tok_secret" });
      }
      return buildJsonResponse(200, []);
    });
    vi.stubGlobal("fetch", fetchImpl);
    renderHangouts();

    await user.click(await screen.findByRole("button", { name: "Start a room" }));
    const sheet = await screen.findByRole("dialog", { name: "Start a room" });
    await user.type(within(sheet).getByLabelText("Room name"), "Puzzle club");
    await user.click(within(sheet).getByRole("radio", { name: /Private/ }));
    expect(within(sheet).getByText("8")).toBeInTheDocument();
    await user.click(within(sheet).getByRole("button", { name: "Create private room" }));

    const invite = await screen.findByRole("dialog", { name: "Hand out the invites" });
    expect(within(invite).getByDisplayValue(/\/join\/tok_secret$/)).toBeInTheDocument();
    expect(inviteToken("room_secret")).toBe("tok_secret");
    expect(JSON.stringify({ ...localStorage })).not.toContain("tok_secret");
    expect(JSON.stringify({ ...sessionStorage })).not.toContain("tok_secret");
    expect(document.cookie).not.toContain("tok_secret");

    // Closing the ticket doesn't strand the host outside a room nobody can find: it takes them in.
    await user.keyboard("{Escape}");
    expect(router.push).toHaveBeenCalledWith("/rooms/room_secret");
  });

  it("asks for a name before opening a room", async () => {
    const user = userEvent.setup();
    vi.stubGlobal("fetch", buildRoomsApiFactory({ rooms: [] }));
    renderHangouts();
    await user.click((await screen.findAllByRole("button", { name: "Start a room" }))[0]!);
    const sheet = await screen.findByRole("dialog", { name: "Start a room" });
    await user.click(within(sheet).getByRole("button", { name: "Open the room" }));
    expect(within(sheet).getByText("Give your room a name.")).toBeInTheDocument();
  });
});
