import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import LobbyPage from "@/app/(app)/lobby/page";
import { guestKeys } from "@/features/guest/guest.queries";
import { buildGuestProfile, GUEST_API } from "@tests/factories/guest.factory";
import { createTestQueryClient } from "@tests/support/query.client";
import { renderWithProviders } from "@tests/support/render.providers";

vi.mock("next/navigation", () => ({ usePathname: () => "/lobby" }));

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
    expect(screen.getByText("No rooms are open right now")).toBeInTheDocument();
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
