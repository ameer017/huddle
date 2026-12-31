import { act, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { resetCsrfToken } from "@/features/guest/guest.api";
import { guestKeys } from "@/features/guest/guest.queries";
import { resetInvites } from "@/features/rooms/rooms.invites";
import { RoomScreen } from "@/features/rooms/rooms.view";
import { buildGuestProfile, GUEST_API } from "@tests/factories/guest.factory";
import { buildFakeConnection, buildParticipant, buildRoomsApiFactory, buildRoomSnapshot, buildRoomSummary } from "@tests/factories/rooms.factory";
import { createTestQueryClient } from "@tests/support/query.client";
import { renderWithProviders } from "@tests/support/render.providers";

const router = vi.hoisted(() => ({ push: vi.fn(), replace: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => router, usePathname: () => "/rooms/room_late" }));

beforeEach(() => vi.stubGlobal("fetch", buildRoomsApiFactory()));
afterEach(() => {
  vi.unstubAllGlobals();
  resetCsrfToken();
  resetInvites();
});

function renderRoom(fake = buildFakeConnection()) {
  const queryClient = createTestQueryClient();
  queryClient.setQueryData(guestKeys.session(GUEST_API), buildGuestProfile());
  renderWithProviders(<RoomScreen publicId="room_late" connect={fake.connect} connectActivity={buildFakeConnection().connect} />, { queryClient });
  return fake;
}

/** You host the room and Night Owl is a member. */
const hostSnapshot = (type: "public" | "matched" = "public") =>
  buildRoomSnapshot({
    room: buildRoomSummary({ occupancy: 2, type }),
    participants: [buildParticipant(), buildParticipant({ publicId: "gst_test", nickname: "Calm Otter", avatarId: "fox", role: type === "matched" ? "member" : "host" })],
  });

const calls = (path: string) => vi.mocked(fetch).mock.calls.filter(([input]) => new URL(String(input)).pathname === path);

async function openOwl(user: ReturnType<typeof userEvent.setup>) {
  await user.click((await screen.findAllByRole("button", { name: "Options for Night Owl" }))[0]!);
  return screen.findByRole("dialog");
}

describe("safety in a room", () => {
  it("doesn't offer options for yourself", async () => {
    renderRoom();
    await screen.findAllByRole("button", { name: "Options for Night Owl" });
    expect(screen.queryByRole("button", { name: "Options for Calm Otter" })).not.toBeInTheDocument();
  });

  it("offers mute, block and report to anyone, with no host tools for a member", async () => {
    const user = userEvent.setup();
    renderRoom();
    const sheet = await openOwl(user);
    expect(within(sheet).getByRole("heading", { name: "Night Owl" })).toBeInTheDocument();
    for (const name of [/Mute for me/, /^Block/, /^Report/]) expect(within(sheet).getByRole("button", { name })).toBeInTheDocument();
    expect(within(sheet).queryByRole("button", { name: /Remove from room/ })).not.toBeInTheDocument();
    expect(within(sheet).getByText(/can't save Night Owl as a friend/)).toBeInTheDocument();
  });

  it("asks first, then mutes and hides their messages", async () => {
    const user = userEvent.setup();
    renderRoom();
    expect(await screen.findByText("Hey!")).toBeInTheDocument();
    const sheet = await openOwl(user);
    await user.click(within(sheet).getByRole("button", { name: /Mute for me/ }));
    const confirm = await screen.findByRole("alertdialog");
    expect(within(confirm).getByText("You can't undo this yet")).toBeInTheDocument();
    expect(calls("/api/mutes")).toHaveLength(0);
    await user.click(within(confirm).getByRole("button", { name: "Mute for me" }));
    expect(await screen.findByText("Muted Night Owl for you. Their messages are hidden in this room.")).toBeInTheDocument();
    expect(calls("/api/mutes")).toHaveLength(1);
    expect(screen.queryByText("Hey!")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Options for Night Owl" })).not.toBeInTheDocument();
  });

  it("cancel goes back without blocking", async () => {
    const user = userEvent.setup();
    renderRoom();
    const sheet = await openOwl(user);
    await user.click(within(sheet).getByRole("button", { name: /^Block/ }));
    await user.click(within(await screen.findByRole("alertdialog")).getByRole("button", { name: "Cancel" }));
    expect(await screen.findByRole("button", { name: /Mute for me/ })).toBeInTheDocument();
    expect(calls("/api/blocks")).toHaveLength(0);
  });

  it("sends a report only once a reason is picked, and can block too", async () => {
    const user = userEvent.setup();
    renderRoom();
    const sheet = await openOwl(user);
    await user.click(within(sheet).getByRole("button", { name: /^Report/ }));
    const send = await screen.findByRole("button", { name: "Pick a reason first" });
    await user.click(send);
    expect(calls("/api/reports")).toHaveLength(0);
    await user.click(screen.getByRole("radio", { name: "Spam" }));
    await user.type(screen.getByLabelText(/Anything else we should know/), "Links everywhere");
    await user.click(screen.getByRole("checkbox", { name: "Also block Night Owl" }));
    await user.click(screen.getByRole("button", { name: "Send report" }));
    expect(await screen.findByRole("heading", { name: "Thanks, we've got it" })).toBeInTheDocument();
    expect(JSON.parse(String(calls("/api/reports")[0]![1]!.body))).toEqual({ guestPublicId: "gst_owl", roomPublicId: "room_late", reason: "spam", details: "Links everywhere" });
    expect(calls("/api/blocks")).toHaveLength(1);
    await user.click(screen.getByRole("button", { name: "Back to the room" }));
    expect(await screen.findByText(/Blocked Night Owl/)).toBeInTheDocument();
  });

  it("says to wait when too many reports were sent", async () => {
    vi.stubGlobal("fetch", buildRoomsApiFactory({ moderationStatus: 429 }));
    const user = userEvent.setup();
    renderRoom();
    const sheet = await openOwl(user);
    await user.click(within(sheet).getByRole("button", { name: /^Report/ }));
    await user.click(await screen.findByRole("radio", { name: "Harassment" }));
    await user.click(screen.getByRole("button", { name: "Send report" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Wait a minute, then try again.");
  });

  it("gives the host remove and mute for everyone", async () => {
    const user = userEvent.setup();
    renderRoom(buildFakeConnection({ snapshot: hostSnapshot() }));
    const sheet = await openOwl(user);
    expect(within(sheet).getByText("You're the host")).toBeInTheDocument();
    await user.click(within(sheet).getByRole("button", { name: /Remove from room/ }));
    await user.click(within(await screen.findByRole("alertdialog")).getByRole("button", { name: "Remove from room" }));
    expect(await screen.findByText("Night Owl was removed and can't come back in.")).toBeInTheDocument();
    expect(calls("/api/rooms/room_late/kick")).toHaveLength(1);
  });

  it("has no host tools in a matched room", async () => {
    const user = userEvent.setup();
    renderRoom(buildFakeConnection({ snapshot: hostSnapshot("matched") }));
    const sheet = await openOwl(user);
    expect(within(sheet).queryByText("You're the host")).not.toBeInTheDocument();
  });
});

describe("when the host acts on you", () => {
  it("shows the removed screen when the host takes you out", async () => {
    const fake = renderRoom();
    await screen.findByText("Hey!");
    act(() => fake.emit("ModerationNotice", { action: "kicked", roomPublicId: "room_late" }));
    expect(await screen.findByRole("heading", { name: "You were removed from this room" })).toBeInTheDocument();
  });

  it("swaps the message box for a note when the host mutes you", async () => {
    const fake = renderRoom();
    expect(await screen.findByLabelText("Message")).toBeInTheDocument();
    act(() => fake.emit("ModerationNotice", { action: "muted", roomPublicId: "room_late" }));
    expect(await screen.findByText("The host muted you here")).toBeInTheDocument();
    expect(screen.queryByLabelText("Message")).not.toBeInTheDocument();
  });

  it("notices a mute from a refused send too", async () => {
    const user = userEvent.setup();
    renderRoom(
      buildFakeConnection({
        handlers: {
          SendMessage: () => {
            throw new Error("HubException: You are muted in this room.");
          },
        },
      }),
    );
    await user.type(await screen.findByLabelText("Message"), "Hello{Enter}");
    await waitFor(() => expect(screen.getByText("The host muted you here")).toBeInTheDocument());
  });

  it("explains you can't come back in after being removed", async () => {
    renderRoom(
      buildFakeConnection({
        handlers: {
          JoinRoom: () => {
            throw new Error("HubException: You cannot join this room.");
          },
        },
      }),
    );
    expect(await screen.findByRole("heading", { name: "You can't rejoin this room" })).toBeInTheDocument();
  });
});

describe("after the host removes you without a notice", () => {
  it("shows the removed screen when the next send is refused and joining again is too", async () => {
    vi.stubGlobal("fetch", buildRoomsApiFactory({ joinStatus: 403 }));
    const user = userEvent.setup();
    renderRoom(
      buildFakeConnection({
        handlers: {
          SendMessage: () => {
            throw new Error("HubException: Room was not found.");
          },
        },
      }),
    );
    await user.type(await screen.findByLabelText("Message"), "Still here?{Enter}");
    expect(await screen.findByRole("heading", { name: "You were removed from this room" })).toBeInTheDocument();
  });

  it("doesn't call it a removal when a refused send can join again", async () => {
    const user = userEvent.setup();
    const fake = buildFakeConnection({
      handlers: {
        SendMessage: () => {
          throw new Error("HubException: Room was not found.");
        },
      },
    });
    renderRoom(fake);
    await user.type(await screen.findByLabelText("Message"), "Still here?{Enter}");
    await waitFor(() => expect(calls("/api/rooms/room_late/join")).toHaveLength(1));
    await waitFor(() => expect(fake.connect).toHaveBeenCalledTimes(2));
    expect(screen.queryByRole("heading", { name: "You were removed from this room" })).not.toBeInTheDocument();
  });

  it("says when the report went through but the block didn't, and lets you block again", async () => {
    vi.stubGlobal("fetch", buildRoomsApiFactory({ blockStatus: 500 }));
    const user = userEvent.setup();
    renderRoom();
    const sheet = await openOwl(user);
    await user.click(within(sheet).getByRole("button", { name: /^Report/ }));
    await user.click(await screen.findByRole("radio", { name: "Spam" }));
    await user.click(screen.getByRole("checkbox", { name: "Also block Night Owl" }));
    await user.click(screen.getByRole("button", { name: "Send report" }));
    expect(await screen.findByRole("heading", { name: "Thanks, we've got it" })).toBeInTheDocument();
    expect(screen.getByRole("alert")).toHaveTextContent("Your report went through, but blocking Night Owl didn't. Try again.");
    expect(calls("/api/reports")).toHaveLength(1);

    vi.stubGlobal("fetch", buildRoomsApiFactory());
    await user.click(screen.getByRole("button", { name: "Block Night Owl" }));
    await waitFor(() => expect(screen.queryByRole("button", { name: "Block Night Owl" })).not.toBeInTheDocument());
    expect(screen.getByText(/You've also blocked Night Owl/)).toBeInTheDocument();
    expect(calls("/api/reports")).toHaveLength(0);
    expect(calls("/api/blocks")).toHaveLength(1);
    await user.click(screen.getByRole("button", { name: "Back to the room" }));
    expect(await screen.findByText(/Blocked Night Owl/)).toBeInTheDocument();
  });

  it("needs a note when the reason is Other", async () => {
    const user = userEvent.setup();
    renderRoom();
    const sheet = await openOwl(user);
    await user.click(within(sheet).getByRole("button", { name: /^Report/ }));
    await user.click(await screen.findByRole("radio", { name: "Something else" }));
    const note = screen.getByLabelText(/Anything else we should know/);
    expect(note).toBeRequired();
    expect(note).toHaveAccessibleDescription("None of the reasons above fit, so tell us what happened.");
    await user.click(screen.getByRole("button", { name: "Add a note first" }));
    expect(calls("/api/reports")).toHaveLength(0);
    await user.type(note, "   ");
    expect(screen.getByRole("button", { name: "Add a note first" })).toBeInTheDocument();
    await user.type(note, "Kept asking where I live");
    await user.click(screen.getByRole("button", { name: "Send report" }));
    expect(await screen.findByRole("heading", { name: "Thanks, we've got it" })).toBeInTheDocument();
    expect(JSON.parse(String(calls("/api/reports")[0]![1]!.body)).reason).toBe("other");
  });

  it("keeps the muted bar after a reload, from the room snapshot", async () => {
    renderRoom(buildFakeConnection({ snapshot: buildRoomSnapshot({ isMuted: true }) }));
    expect(await screen.findByText("The host muted you here")).toBeInTheDocument();
    expect(screen.queryByLabelText("Message")).not.toBeInTheDocument();
  });

  it("hides the icebreakers once you're muted", async () => {
    const fake = renderRoom(buildFakeConnection({ snapshot: buildRoomSnapshot({ messages: [], presence: [{ publicId: "gst_test", nickname: "Calm Otter", avatarId: "fox" }] }) }));
    expect(await screen.findByRole("group", { name: "Icebreakers" })).toBeInTheDocument();
    act(() => fake.emit("ModerationNotice", { action: "muted", roomPublicId: "room_late" }));
    await waitFor(() => expect(screen.queryByRole("group", { name: "Icebreakers" })).not.toBeInTheDocument());
  });
});
