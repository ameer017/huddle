import { screen, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { SideNav } from "@/components/shell/nav.side";
import { renderWithProviders } from "@tests/support/render.providers";

vi.mock("next/navigation", () => ({ usePathname: () => "/lobby" }));

describe("SideNav", () => {
  it("does not make Communities a link before it exists", () => {
    renderWithProviders(<SideNav />);
    const nav = screen.getByRole("navigation", { name: "Primary" });
    expect(within(nav).queryByRole("link", { name: /communities/i })).not.toBeInTheDocument();
    expect(within(nav).getByText("Communities").closest("[aria-disabled]")).toHaveAttribute("aria-disabled", "true");
  });
});
