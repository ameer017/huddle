import { act, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { resetCsrfToken } from "@/features/guest/guest.api";
import { guestKeys } from "@/features/guest/guest.queries";
import { inviteToken, resetInvites } from "@/features/rooms/rooms.invites";
import { RoomScreen } from "@/features/rooms/rooms.view";
import { buildGuestProfile, GUEST_API } from "@tests/factories/guest.factory";
import { buildChatMessage, buildFakeConnection, buildRoomsApiFactory, buildParticipant, buildPresenceGuest, buildRoomSnapshot, buildRoomSummary } from "@tests/factories/rooms.factory";
import { createTestQueryClient } from "@tests/support/query.client";
import { renderWithProviders } from "@tests/support/render.providers";

const router = vi.hoisted(() => ({ push: vi.fn(), replace: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => router, usePathname: () => "/rooms/room_late" }));

beforeEach(() => vi.stubGlobal("fetch", buildRoomsApiFactory()));
afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
  router.push.mockReset();
  resetCsrfToken();
  resetInvites();
});

function renderRoom(fake = buildFakeConnection()) {
  const queryClient = createTestQueryClient();
  queryClient.setQueryData(guestKeys.session(GUEST_API), buildGuestProfile());
  const view = renderWithProviders(<RoomScreen publicId="room_late" connect={fake.connect} connectActivity={buildFakeConnection().connect} />, { queryClient });
  return Object.assign(fake, { unmount: view.unmount });
}

const leaveCalls = () => vi.mocked(fetch).mock.calls.filter(([input]) => new URL(String(input)).pathname === "/api/rooms/room_late/leave");
const owlLeft = { ...buildPresenceGuest(), state: "left" };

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

  it("shows a sent message before the server answers", async () => {
    const user = userEvent.setup();
    let release: ((value: unknown) => void) | undefined;
    renderRoom(
      buildFakeConnection({
        handlers: {
          SendMessage: () =>
            new Promise((resolve) => {
              release = resolve;
            }),
        },
      }),
    );
    const box = await screen.findByLabelText("Message");
    await user.type(box, "On its way{Enter}");
    expect(await screen.findByText("On its way")).toBeInTheDocument();
    expect(box).toHaveValue("");
    release?.(buildChatMessage({ senderPublicId: "gst_test", nickname: "Calm Otter", avatarId: "fox", body: "On its way", createdAt: "2026-12-24T20:11:00Z" }));
    expect(await screen.findAllByText("On its way")).toHaveLength(1);
  });

  it("lets anyone copy a public room's link from Room details", async () => {
    const user = userEvent.setup();
    renderRoom();
    await user.click(await screen.findByRole("button", { name: "Room details" }));
    expect(await screen.findByDisplayValue(/\/rooms\/room_late$/)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Copy link" })).toBeInTheDocument();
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
    vi.stubGlobal("fetch", buildRoomsApiFactory({ joinStatus: 404 }));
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

  it("gives the seat back when the guest goes Back instead of pressing Leave", async () => {
    const fake = renderRoom();
    await screen.findByText("Hey!");
    fake.unmount();
    await waitFor(() => expect(leaveCalls()).toHaveLength(1));
  });

  it("doesn't leave twice after pressing Leave", async () => {
    const user = userEvent.setup();
    const fake = renderRoom();
    await screen.findByText("Hey!");
    await user.click(screen.getAllByRole("button", { name: /Leave/ })[0]!);
    fake.unmount();
    await waitFor(() => expect(leaveCalls()).toHaveLength(1));
    await new Promise((resolve) => setTimeout(resolve, 20));
    expect(leaveCalls()).toHaveLength(1);
  });

  it("doesn't try to leave a room that has closed", async () => {
    const fake = renderRoom();
    await screen.findByText("Hey!");
    act(() => fake.emit("RoomClosed", "room_late"));
    await screen.findByRole("heading", { name: "This room has closed" });
    fake.unmount();
    await new Promise((resolve) => setTimeout(resolve, 20));
    expect(leaveCalls()).toHaveLength(0);
  });

  it("frees the seat when someone leaves, by asking the API for the room again", async () => {
    const me = { publicId: "gst_test", nickname: "Calm Otter", avatarId: "fox" };
    const after = buildRoomSnapshot({ room: buildRoomSummary({ occupancy: 1 }), participants: [buildParticipant({ ...me, role: "member" })], presence: [me] });
    const fake = renderRoom(buildFakeConnection({ handlers: { GetSnapshot: () => after } }));
    expect((await screen.findAllByRole("img", { name: "Seats taken: 2 of 12" })).length).toBeGreaterThan(0);
    act(() => fake.emit("PresenceChanged", owlLeft));
    await waitFor(() => expect(fake.invoke).toHaveBeenCalledWith("GetSnapshot", "room_late"), { timeout: 2000 });
    expect((await screen.findAllByRole("img", { name: "Seats taken: 1 of 12" })).length).toBeGreaterThan(0);
  });

  it("only says someone headed out if they stay gone, so a quick reconnect shows nothing", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const fake = renderRoom();
    await screen.findByText("Hey!");
    act(() => fake.emit("PresenceChanged", owlLeft));
    act(() => fake.emit("PresenceChanged", { ...buildPresenceGuest(), state: "joined" }));
    act(() => vi.advanceTimersByTime(6000));
    expect(screen.queryByText("Night Owl headed out")).not.toBeInTheDocument();
    expect(screen.queryByText("Night Owl pulled up a chair")).not.toBeInTheDocument();

    act(() => fake.emit("PresenceChanged", owlLeft));
    expect(screen.queryByText("Night Owl headed out")).not.toBeInTheDocument();
    act(() => vi.advanceTimersByTime(6000));
    expect(await screen.findByText("Night Owl headed out")).toBeInTheDocument();
  });

  it("keeps messages that arrive while the room is still loading", async () => {
    const holder: { emit?: (event: string, ...args: unknown[]) => void } = {};
    const fake = buildFakeConnection({
      handlers: {
        JoinRoom: () => {
          holder.emit?.("MessageReceived", buildChatMessage({ body: "Just in time", createdAt: "2026-12-24T20:30:00Z" }));
          return buildRoomSnapshot();
        },
      },
    });
    holder.emit = fake.emit;
    renderRoom(fake);
    expect(await screen.findByText("Just in time")).toBeInTheDocument();
    expect(screen.getByText("Hey!")).toBeInTheDocument();
  });

  it("gets a fresh anti-forgery token and tries once more when the handshake is turned away", async () => {
    const fake = buildFakeConnection();
    vi.mocked(fake.connection.start).mockRejectedValueOnce(new Error("Failed to complete negotiation with the server: Error: Bad Request: Status code '400'"));
    renderRoom(fake);
    expect(await screen.findByText("Hey!")).toBeInTheDocument();
    expect(fake.connect).toHaveBeenCalledTimes(2);
    const csrfCalls = vi.mocked(fetch).mock.calls.filter(([input]) => new URL(String(input)).pathname === "/api/guest/csrf");
    expect(csrfCalls).toHaveLength(2);
  });

  it("shows the closed screen when the room's time runs out while you're in it", async () => {
    const soon = buildRoomSnapshot({ room: buildRoomSummary({ occupancy: 2, expiresAt: new Date(Date.now() + 300).toISOString() }) });
    renderRoom(buildFakeConnection({ snapshot: soon }));
    await screen.findByText("Hey!");
    expect(await screen.findByRole("heading", { name: "This room has closed" }, { timeout: 2000 })).toBeInTheDocument();
  });

  it("lets the private-room host mint a new invite when this tab no longer has one", async () => {
    const user = userEvent.setup();
    const me = { publicId: "gst_test", nickname: "Calm Otter", avatarId: "fox" };
    const secret = buildRoomSummary({ publicId: "room_late", title: "Puzzle club", type: "private", capacity: 8, occupancy: 1 });
    vi.stubGlobal("fetch", buildRoomsApiFactory({ rooms: [secret], mine: [secret], invitationToken: "tok_new" }));
    renderRoom(
      buildFakeConnection({
        snapshot: buildRoomSnapshot({
          room: secret,
          participants: [buildParticipant({ ...me, role: "host" })],
          presence: [me],
          messages: [],
        }),
      }),
    );
    await user.click(await screen.findByRole("button", { name: "Room details" }));
    expect(await screen.findByText("This tab no longer has the invite link. Make a new one to share; the old link will stop working.")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Make a new invite" }));
    await user.click(screen.getByRole("button", { name: "Yes, make a new one" }));
    expect(await screen.findByDisplayValue(/\/join\/tok_new$/)).toBeInTheDocument();
    expect(inviteToken("room_late")).toBe("tok_new");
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
