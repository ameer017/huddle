import { screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { resetCsrfToken } from "@/features/guest/guest.api";
import { guestKeys } from "@/features/guest/guest.queries";
import { resetInvites } from "@/features/rooms/rooms.invites";
import { JoinInviteScreen } from "@/features/rooms/rooms.join";
import { buildFakeGuestApi, buildGuestProfile, CSRF_TOKEN, GUEST_API } from "@tests/factories/guest.factory";
import { buildJsonResponse } from "@tests/factories/http.factory";
import { buildRoomSummary } from "@tests/factories/rooms.factory";
import { createTestQueryClient } from "@tests/support/query.client";
import { renderWithProviders } from "@tests/support/render.providers";

const router = vi.hoisted(() => ({ push: vi.fn(), replace: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => router, usePathname: () => "/join/tok" }));

afterEach(() => {
  vi.unstubAllGlobals();
  router.replace.mockReset();
  resetCsrfToken();
  resetInvites();
});

function inviteApi(status: number, title = "") {
  return vi.fn<(input: RequestInfo | URL, init?: RequestInit) => Promise<Response>>(async (input) => {
    const url = new URL(String(input));
    if (url.pathname === "/api/guest/csrf") return buildJsonResponse(200, { token: CSRF_TOKEN });
    if (url.pathname === "/api/invitations/join") {
      return status === 200 ? buildJsonResponse(200, buildRoomSummary({ publicId: "room_secret", type: "private" })) : buildJsonResponse(status, { title, status });
    }
    return buildJsonResponse(404, {});
  });
}

function renderJoin(guest = buildGuestProfile()) {
  const queryClient = createTestQueryClient();
  queryClient.setQueryData(guestKeys.session(GUEST_API), guest);
  renderWithProviders(<JoinInviteScreen token="tok_secret" />, { queryClient });
}

describe("JoinInviteScreen", () => {
  it("joins with the invite and swaps the address for the room's", async () => {
    const fetchImpl = inviteApi(200);
    vi.stubGlobal("fetch", fetchImpl);
    renderJoin();
    await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/rooms/room_secret"));
    const joinCall = fetchImpl.mock.calls.find(([input]) => String(input).endsWith("/api/invitations/join"));
    expect(JSON.parse(String(joinCall?.[1]?.body))).toEqual({ token: "tok_secret" });
  });

  it("says the invite doesn't open anything when it's wrong or used up", async () => {
    vi.stubGlobal("fetch", inviteApi(404, "Room was not found."));
    renderJoin();
    expect(await screen.findByRole("heading", { name: "This invite doesn't open anything" })).toBeInTheDocument();
  });

  it("says every seat is taken when the room is full", async () => {
    vi.stubGlobal("fetch", inviteApi(409, "Room is full."));
    renderJoin();
    expect(await screen.findByRole("heading", { name: "Every seat is taken" })).toBeInTheDocument();
  });

  it("takes the invite to the front door in the address when there's no guest yet, so a refresh keeps it", async () => {
    vi.stubGlobal("fetch", buildFakeGuestApi().fetch);
    const queryClient = createTestQueryClient();
    queryClient.setQueryData(guestKeys.session(GUEST_API), null);
    renderWithProviders(<JoinInviteScreen token="tok_secret" />, { queryClient });
    await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/?invite=tok_secret"));
  });

  it("sends a guest who still needs a name to the welcome screen with the invite", async () => {
    vi.stubGlobal("fetch", buildFakeGuestApi().fetch);
    renderJoin(buildGuestProfile({ nickname: null, avatarId: null, hasCompletedOnboarding: false }));
    await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/welcome?invite=tok_secret"));
  });
});
