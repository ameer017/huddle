import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it } from "vitest";
import { ThemeToggle } from "@/features/theme/theme.toggle";
import { THEME_STORAGE_KEY } from "@/features/theme/theme.preference";
import { renderWithProviders } from "@tests/support/render.providers";

afterEach(() => {
  window.localStorage.removeItem(THEME_STORAGE_KEY);
  delete document.documentElement.dataset.theme;
});

describe("ThemeToggle", () => {
  it("shows the current appearance and cycles system, light, then dark", async () => {
    renderWithProviders(<ThemeToggle />);
    const button = screen.getByRole("button", { name: "Switch to light theme" });

    await userEvent.click(button);
    expect(window.localStorage.getItem(THEME_STORAGE_KEY)).toBe("light");
    expect(document.documentElement.dataset.theme).toBe("light");
    expect(screen.getByRole("button", { name: "Switch to dark theme" })).toBeInTheDocument();

    await userEvent.click(screen.getByRole("button", { name: "Switch to dark theme" }));
    expect(window.localStorage.getItem(THEME_STORAGE_KEY)).toBe("dark");
    expect(document.documentElement.dataset.theme).toBe("dark");
    expect(screen.getByRole("button", { name: "Switch to system theme" })).toBeInTheDocument();

    await userEvent.click(screen.getByRole("button", { name: "Switch to system theme" }));
    expect(window.localStorage.getItem(THEME_STORAGE_KEY)).toBeNull();
    expect(screen.getByRole("button", { name: "Switch to light theme" })).toBeInTheDocument();
  });
});
