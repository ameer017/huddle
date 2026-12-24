import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { BottomNav } from "@/components/shell/nav.bottom";
import { LOCALE_COOKIE } from "@/internationalization/internationalization.config";
import { LanguageMenu } from "@/internationalization/internationalization.language-control";
import { renderWithProviders } from "@tests/support/render.providers";

const refresh = vi.fn();
vi.mock("next/navigation", () => ({ usePathname: () => "/lobby", useRouter: () => ({ refresh }) }));

afterEach(() => {
  document.cookie = `${LOCALE_COOKIE}=; path=/; max-age=0`;
  document.documentElement.lang = "";
  document.documentElement.dir = "";
  refresh.mockClear();
});

describe("InternationalizationProvider", () => {
  it("renders components in the chosen language", () => {
    renderWithProviders(<BottomNav />, { locale: "pt" });
    expect(screen.getByRole("navigation", { name: "Navegação principal" })).toHaveTextContent("Descobrir");
    expect(screen.getByRole("link", { name: "Descobrir" })).toHaveAttribute("aria-current", "page");
  });
});

describe("LanguageMenu", () => {
  it("stays closed until the current language is clicked", () => {
    renderWithProviders(<LanguageMenu />, { locale: "fr" });
    expect(screen.getByRole("button", { name: "Langue" })).toHaveTextContent("Français");
    expect(screen.queryByRole("listbox")).not.toBeInTheDocument();
  });

  it("lists all five languages in their own names and marks the current one", async () => {
    renderWithProviders(<LanguageMenu />, { locale: "fr" });
    await userEvent.click(screen.getByRole("button", { name: "Langue" }));
    const options = screen.getAllByRole("option");
    expect(options.map((o) => o.textContent)).toEqual([
      expect.stringContaining("English"),
      expect.stringContaining("Français"),
      expect.stringContaining("Português"),
      expect.stringContaining("Español"),
      expect.stringContaining("العربية"),
    ]);
    expect(screen.getByRole("option", { name: "Français" })).toHaveAttribute("aria-selected", "true");
  });

  it("gives each option one name for screen readers, with the translated name as its description", async () => {
    renderWithProviders(<LanguageMenu />, { locale: "fr" });
    await userEvent.click(screen.getByRole("button", { name: "Langue" }));
    // In French, "Français" and "français" are the same word, so it is shown and read once.
    const french = screen.getByRole("option", { name: "Français" });
    expect(french).not.toHaveAttribute("aria-describedby");
    expect(french.textContent).toBe("Français");
    const arabic = screen.getByRole("option", { name: "العربية" });
    expect(arabic).toHaveAccessibleDescription("arabe");
  });

  it("saves the choice in a cookie, switches direction and re-renders", async () => {
    render(<LanguageMenu />);
    await userEvent.click(screen.getByRole("button", { name: "Language" }));
    await userEvent.click(screen.getByRole("option", { name: "العربية" }));
    expect(document.cookie).toContain(`${LOCALE_COOKIE}=ar`);
    expect(document.documentElement.lang).toBe("ar");
    expect(document.documentElement.dir).toBe("rtl");
    expect(refresh).toHaveBeenCalledOnce();
    expect(screen.queryByRole("listbox")).not.toBeInTheDocument();
  });

  it("closes without changing language when the current one is picked again", async () => {
    render(<LanguageMenu />);
    await userEvent.click(screen.getByRole("button", { name: "Language" }));
    await userEvent.click(screen.getByRole("option", { name: "English" }));
    expect(refresh).not.toHaveBeenCalled();
    expect(screen.queryByRole("listbox")).not.toBeInTheDocument();
  });
});
