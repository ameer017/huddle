import { render, screen, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { isDevStatusEnabled } from "@/lib/config";
import { BottomNav } from "./BottomNav";
import { isActive } from "./navItems";

vi.mock("next/navigation", () => ({ usePathname: () => "/lobby" }));

describe("BottomNav", () => {
  it("has the five destinations in order and marks the current one", () => {
    render(<BottomNav />);
    const nav = screen.getByRole("navigation", { name: "Primary" });
    const labels = ["Discover", "Activities", "Hangouts", "Communities", "Profile"];
    expect(nav.textContent).toMatch(new RegExp(labels.join(".*")));
    expect(within(nav).getByRole("link", { name: "Discover" })).toHaveAttribute("aria-current", "page");
    expect(within(nav).getByRole("link", { name: "Activities" })).not.toHaveAttribute("aria-current");
  });

  it("does not make Communities a link before it exists", () => {
    render(<BottomNav />);
    const nav = screen.getByRole("navigation", { name: "Primary" });
    expect(within(nav).queryByRole("link", { name: /communities/i })).not.toBeInTheDocument();
    expect(within(nav).getByText("Communities").closest("[aria-disabled]")).toHaveAttribute("aria-disabled", "true");
  });
});

describe("isActive", () => {
  it("matches the route and its children only", () => {
    expect(isActive("/rooms", "/rooms")).toBe(true);
    expect(isActive("/rooms", "/rooms/abc")).toBe(true);
    expect(isActive("/rooms", "/roomsx")).toBe(false);
  });
});

describe("isDevStatusEnabled", () => {
  it("is on in development and off in production unless overridden", () => {
    expect(isDevStatusEnabled(undefined, "development")).toBe(true);
    expect(isDevStatusEnabled(undefined, "production")).toBe(false);
    expect(isDevStatusEnabled("true", "production")).toBe(true);
    expect(isDevStatusEnabled("false", "development")).toBe(false);
  });
});
