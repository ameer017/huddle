import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { BottomNav } from "@/components/shell/nav.bottom";
import { LOCALE_COOKIE } from "./internationalization.config";
import { LanguageControl } from "./internationalization.language-control";
import { InternationalizationProvider } from "./internationalization.provider";
import { allMessages } from "./internationalization.messages";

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
    render(
      <InternationalizationProvider locale="pt" messages={allMessages.pt}>
        <BottomNav />
      </InternationalizationProvider>,
    );
    expect(screen.getByRole("navigation", { name: "Navegação principal" })).toHaveTextContent("Descobrir");
    expect(screen.getByRole("link", { name: "Descobrir" })).toHaveAttribute("aria-current", "page");
  });
});

describe("LanguageControl", () => {
  it("lists all five languages in their own names and marks the current one", () => {
    render(
      <InternationalizationProvider locale="fr" messages={allMessages.fr}>
        <LanguageControl labelledBy="x" />
      </InternationalizationProvider>,
    );
    const options = screen.getAllByRole("radio");
    expect(options.map((o) => o.textContent)).toEqual([
      expect.stringContaining("English"),
      expect.stringContaining("Français"),
      expect.stringContaining("Português"),
      expect.stringContaining("Español"),
      expect.stringContaining("العربية"),
    ]);
    expect(screen.getByRole("radio", { name: /Français/ })).toHaveAttribute("aria-checked", "true");
  });

  it("gives each option one name for screen readers, with the translated name as its description", () => {
    render(
      <InternationalizationProvider locale="fr" messages={allMessages.fr}>
        <LanguageControl labelledBy="x" />
      </InternationalizationProvider>,
    );
    // In French, "Français" and "français" are the same word, so it is shown and read once.
    const french = screen.getByRole("radio", { name: "Français" });
    expect(french).not.toHaveAttribute("aria-describedby");
    expect(french.textContent).toBe("Français");
    const arabic = screen.getByRole("radio", { name: "العربية" });
    expect(arabic).toHaveAccessibleDescription("arabe");
  });

  it("saves the choice in a cookie, switches direction and re-renders", async () => {
    render(<LanguageControl labelledBy="x" />);
    await userEvent.click(screen.getByRole("radio", { name: /العربية/ }));
    expect(document.cookie).toContain(`${LOCALE_COOKIE}=ar`);
    expect(document.documentElement.lang).toBe("ar");
    expect(document.documentElement.dir).toBe("rtl");
    expect(refresh).toHaveBeenCalledOnce();
  });

  it("does nothing when the current language is picked again", async () => {
    render(<LanguageControl labelledBy="x" />);
    await userEvent.click(screen.getByRole("radio", { name: /English/ }));
    expect(refresh).not.toHaveBeenCalled();
  });
});
