import { act, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { resetCsrfToken } from "@/features/guest/guest.api";
import { guestKeys } from "@/features/guest/guest.queries";
import { RoomScreen } from "@/features/rooms/rooms.view";
import { buildGuestProfile, GUEST_API } from "@tests/factories/guest.factory";
import { buildChatMessage, buildFakeConnection, buildFakeRoomsApi, buildPresenceGuest, buildRoomSnapshot } from "@tests/factories/rooms.factory";
import { createTestQueryClient } from "@tests/support/query.client";
import { renderWithProviders } from "@tests/support/render.providers";

const router = vi.hoisted(() => ({ push: vi.fn(), replace: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => router, usePathname: () => "/rooms/room_late" }));

beforeEach(() => vi.stubGlobal("fetch", buildFakeRoomsApi()));
afterEach(() => {
  vi.unstubAllGlobals();
  router.push.mockReset();
  resetCsrfToken();
});

function renderRoom(fake = buildFakeConnection()) {
  const queryClient = createTestQueryClient();
  queryClient.setQueryData(guestKeys.session(GUEST_API), buildGuestProfile());
  renderWithProviders(<RoomScreen publicId="room_late" connect={fake.connect} />, { queryClient });
  return fake;
}

describe("RoomScreen", () => {
  it("joins over the live connection and shows the conversation", async () => {
    const fake = renderRoom();
    expect(await screen.findByText("Hey!")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Room details" })).toHaveTextContent("Late night chat");
    expect(screen.getByRole("button", { name: "Room details" })).toHaveTextContent("2 here");
    expect(fake.invoke).toHaveBeenCalledWith("JoinRoom", "room_late");
  });

  it("sends a message with Enter and shows it once", async () => {
    const user = userEvent.setup();
    const fake = renderRoom();
    const box = await screen.findByLabelText("Message");
    await user.type(box, "Hi all{Enter}");
    expect(fake.invoke).toHaveBeenCalledWith("SendMessage", "room_late", "Hi all");
    expect(await screen.findAllByText("Hi all")).toHaveLength(1);
    expect(box).toHaveValue("");
  });

  it("shows live arrivals and who's typing", async () => {
    const fake = renderRoom();
    await screen.findByText("Hey!");
    act(() => fake.emit("PresenceChanged", { ...buildPresenceGuest({ publicId: "gst_badger", nickname: "Lucky Badger", avatarId: "bunny" }), state: "joined" }));
    expect(await screen.findByText("Lucky Badger pulled up a chair")).toBeInTheDocument();
    act(() => fake.emit("TypingChanged", { ...buildPresenceGuest(), typing: true }));
    expect(await screen.findByText("Night Owl is typing")).toBeInTheDocument();
    act(() => fake.emit("MessageReceived", buildChatMessage({ body: "Evening!", createdAt: "2026-12-24T20:09:00Z" })));
    expect(await screen.findByText("Evening!")).toBeInTheDocument();
    expect(screen.queryByText("Night Owl is typing")).not.toBeInTheDocument();
  });

  it("pauses sending while reconnecting and catches up when the connection is back", async () => {
    const fake = renderRoom();
    await screen.findByText("Hey!");
    act(() => fake.drop());
    expect(await screen.findByText("Reconnecting… messages will catch up.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Send" })).toHaveAttribute("aria-disabled", "true");

    act(() => fake.restore());
    await waitFor(() => expect(screen.queryByText("Reconnecting… messages will catch up.")).not.toBeInTheDocument());
    expect(fake.invoke.mock.calls.filter(([method]) => method === "JoinRoom")).toHaveLength(2);
  });

  it("offers Try again when the connection is lost, and connects afresh", async () => {
    const user = userEvent.setup();
    const fake = renderRoom();
    await screen.findByText("Hey!");
    act(() => fake.lose());
    expect(await screen.findByText("Lost the connection.")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Try again" }));
    await waitFor(() => expect(fake.connect).toHaveBeenCalledTimes(2));
  });

  it("joins a public room from its link when the guest isn't in it yet", async () => {
    let first = true;
    const fake = buildFakeConnection({
      handlers: {
        JoinRoom: () => {
          if (first) {
            first = false;
            throw new Error("HubException: Room was not found.");
          }
          return buildRoomSnapshot();
        },
      },
    });
    renderRoom(fake);
    expect(await screen.findByText("Hey!")).toBeInTheDocument();
    const calls = vi.mocked(fetch).mock.calls.map(([input]) => new URL(String(input)).pathname);
    expect(calls).toContain("/api/rooms/room_late/join");
  });

  it("says the room isn't here when it's private and the guest has no invite", async () => {
    vi.stubGlobal("fetch", buildFakeRoomsApi({ joinStatus: 404 }));
    renderRoom(buildFakeConnection({ handlers: { JoinRoom: () => Promise.reject(new Error("HubException: Room was not found.")) } }));
    expect(await screen.findByRole("heading", { name: "This room isn't here" })).toBeInTheDocument();
  });

  it("shows the closed screen when the host closes the room", async () => {
    const fake = renderRoom();
    await screen.findByText("Hey!");
    act(() => fake.emit("RoomClosed", "room_late"));
    expect(await screen.findByRole("heading", { name: "This room has closed" })).toBeInTheDocument();
  });

  it("offers icebreakers to the first one in", async () => {
    const user = userEvent.setup();
    const me = { publicId: "gst_test", nickname: "Calm Otter", avatarId: "fox" };
    renderRoom(buildFakeConnection({ snapshot: buildRoomSnapshot({ messages: [], presence: [me] }) }));
    await user.click(await screen.findByRole("button", { name: "Tea or coffee?" }));
    expect(screen.getByLabelText("Message")).toHaveValue("Tea or coffee?");
  });

  it("goes back to Hangouts straight away and leaves through the API", async () => {
    const user = userEvent.setup();
    renderRoom();
    await screen.findByText("Hey!");
    await user.click(screen.getAllByRole("button", { name: /Leave/ })[0]!);
    expect(router.push).toHaveBeenCalledWith("/rooms");
    await waitFor(() => {
      const calls = vi.mocked(fetch).mock.calls.map(([input]) => new URL(String(input)).pathname);
      expect(calls).toContain("/api/rooms/room_late/leave");
    });
  });
});
