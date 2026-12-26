import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { resetCsrfToken } from "@/features/guest/guest.api";
import { guestKeys } from "@/features/guest/guest.queries";
import { QuickMatchCard } from "@/features/lobby/lobby.quick-match";
import { buildGuestProfile, GUEST_API } from "@tests/factories/guest.factory";
import { buildMatchmakingApi, callsTo } from "@tests/factories/matchmaking.factory";
import { createTestQueryClient } from "@tests/support/query.client";
import { renderWithProviders } from "@tests/support/render.providers";

const router = vi.hoisted(() => ({ push: vi.fn(), replace: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => router, usePathname: () => "/lobby" }));

let api = buildMatchmakingApi();
beforeEach(() => {
  api = buildMatchmakingApi();
  vi.stubGlobal("fetch", api);
});
afterEach(() => {
  vi.unstubAllGlobals();
  router.push.mockReset();
  resetCsrfToken();
});

function render(locale?: "fr") {
  const queryClient = createTestQueryClient();
  queryClient.setQueryData(guestKeys.session(GUEST_API), buildGuestProfile());
  return renderWithProviders(<QuickMatchCard />, { queryClient, locale });
}

describe("QuickMatchCard", () => {
  it("queues for the picked game and opens the waiting screen", async () => {
    const user = userEvent.setup();
    render();
    await user.click(screen.getByRole("radio", { name: "Find the Impostor" }));
    await user.click(screen.getByRole("button", { name: /find a match/i }));
    await waitFor(() => expect(router.push).toHaveBeenCalledWith("/match?new=1"));
    const [call] = callsTo(api, "/api/matchmaking/quick");
    expect(call?.body).toEqual({ activity: "impostor" });
    expect(call?.headers).toMatchObject({ "X-CSRF-Token": "csrf-test-token" });
  });

  it("says so when matchmaking is down, and stays put", async () => {
    const user = userEvent.setup();
    vi.stubGlobal("fetch", buildMatchmakingApi({ startStatus: 503 }));
    render();
    await user.click(screen.getByRole("button", { name: /find a match/i }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Matchmaking is taking a break.");
    expect(router.push).not.toHaveBeenCalled();
  });

  it("asks you to slow down after too many searches", async () => {
    const user = userEvent.setup();
    vi.stubGlobal("fetch", buildMatchmakingApi({ startStatus: 429 }));
    render();
    await user.click(screen.getByRole("button", { name: /find a match/i }));
    expect(await screen.findByRole("alert")).toHaveTextContent("That's a lot of searches in a row.");
  });

  it("starts a custom match with a group size inside the game's range and a language", async () => {
    const user = userEvent.setup();
    render();
    await user.click(screen.getByRole("button", { name: "Custom" }));
    const sheet = await screen.findByRole("dialog", { name: "Custom match" });
    await user.click(within(sheet).getByRole("radio", { name: /Find the Impostor/ }));
    expect(within(sheet).getByText("Find the Impostor takes 2 to 8 players")).toBeInTheDocument();
    const fewer = within(sheet).getByRole("button", { name: "Fewer players" });
    expect(fewer).not.toBeDisabled();
    await user.click(within(sheet).getByRole("button", { name: "More players" }));
    await user.click(within(sheet).getByRole("radio", { name: "Español" }));
    await user.click(within(sheet).getByRole("button", { name: "Find my group" }));
    await waitFor(() => expect(router.push).toHaveBeenCalledWith("/match?new=1"));
    expect(callsTo(api, "/api/matchmaking/custom")[0]?.body).toEqual({ activity: "impostor", groupSize: 5, language: "es" });
  });

  it("defaults the custom language to the one the app is in", async () => {
    const user = userEvent.setup();
    render("fr");
    await user.click(screen.getByRole("button", { name: "Personnalisé" }));
    const sheet = await screen.findByRole("dialog", { name: "Partie personnalisée" });
    expect(within(sheet).getByRole("radio", { name: "Français" })).toBeChecked();
  });
});
