import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import LobbyPage from "@/app/lobby/page";

vi.mock("next/navigation", () => ({ usePathname: () => "/lobby" }));

describe("Lobby", () => {
  it("shows honest empty states instead of people or rooms", () => {
    render(<LobbyPage />);
    expect(screen.getByRole("heading", { name: "People online" })).toBeInTheDocument();
    expect(screen.getByText("Nobody's showing here yet")).toBeInTheDocument();
    expect(screen.getByText("No rooms are open right now")).toBeInTheDocument();
  });

  it("never renders invented online or room counts", () => {
    const { container } = render(<LobbyPage />);
    const text = container.textContent ?? "";
    expect(text).not.toMatch(/\d+\s*(online|people|players|open|rooms?|members)\b/i);
  });

  it("lets you pick a Quick Match activity but does not pretend to queue", async () => {
    render(<LobbyPage />);
    const impostor = screen.getByRole("radio", { name: "Find the Impostor" });
    await userEvent.click(impostor);
    expect(impostor).toHaveAttribute("aria-checked", "true");
    expect(screen.getByRole("radio", { name: "Trivia Battle" })).toHaveAttribute("aria-checked", "false");
    const findMatch = screen.getByRole("button", { name: /find a match/i });
    expect(findMatch).toHaveAttribute("aria-disabled", "true");
    expect(findMatch).toHaveAccessibleDescription("Matchmaking opens in an upcoming release.");
  });

  it("lists the three MVP activities", () => {
    render(<LobbyPage />);
    for (const title of ["Trivia Battle", "Would You Rather", "Find the Impostor"]) {
      expect(screen.getByRole("heading", { name: title })).toBeInTheDocument();
    }
  });
});
