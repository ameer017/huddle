import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { resetCsrfToken } from "@/features/guest/guest.api";
import { CreateGuestScreen } from "@/features/guest/guest.create";
import { EntryScreen } from "@/features/guest/guest.entry";
import { GuestGate } from "@/features/guest/guest.gate";
import { GuestIdentitySettings, GuestSessionSettings } from "@/features/guest/guest.profile-settings";
import { guestKeys } from "@/features/guest/guest.queries";
import { guestRedirect } from "@/features/guest/guest.route";
import { buildAttestedGuest, buildFakeGuestApi, buildGuestProfile, CSRF_TOKEN, GUEST_API } from "@tests/factories/guest.factory";
import { createTestQueryClient } from "@tests/support/query.client";
import { renderWithProviders } from "@tests/support/render.providers";

const router = vi.hoisted(() => ({ push: vi.fn(), replace: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => router, usePathname: () => "/" }));

beforeEach(() => {
  localStorage.clear();
  sessionStorage.clear();
});

afterEach(() => {
  vi.unstubAllGlobals();
  router.push.mockReset();
  router.replace.mockReset();
  resetCsrfToken();
});

function useFakeApi(options?: Parameters<typeof buildFakeGuestApi>[0]) {
  const api = buildFakeGuestApi(options);
  vi.stubGlobal("fetch", api.fetch);
  return api;
}

describe("guestRedirect", () => {
  const onboarded = buildGuestProfile();
  const attested = buildAttestedGuest();
  const fresh = buildAttestedGuest({ ageAttested: false });
  const unfinishedAge = buildGuestProfile({ ageAttested: false, hasCompletedOnboarding: true });

  it.each([
    ["entry", null, false, false, null],
    ["entry", fresh, true, false, null],
    ["entry", attested, true, false, "/welcome"],
    ["entry", onboarded, true, false, "/lobby"],
    ["attested", null, false, false, "/"],
    ["attested", fresh, true, false, "/"],
    ["attested", attested, true, false, null],
    ["attested", onboarded, true, false, "/lobby"],
    ["onboarded", null, false, false, "/"],
    ["onboarded", null, true, false, "/session-ended"],
    ["onboarded", null, true, true, "/"],
    ["onboarded", attested, true, false, "/welcome"],
    ["onboarded", unfinishedAge, true, false, "/"],
    ["onboarded", onboarded, true, false, null],
  ] as const)("need %s with %o (had guest: %s, ended by guest: %s) → %s", (need, guest, hadGuest, endedByGuest, target) => {
    expect(guestRedirect(need, guest, hadGuest, endedByGuest)).toBe(target);
  });
});

describe("Entry", () => {
  it("shows the adults-only notice, then starts a session and confirms age in one tap", async () => {
    const api = useFakeApi();
    renderWithProviders(<EntryScreen />);

    expect(await screen.findByRole("heading", { name: "For adults only" })).toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: "I'm 18+, let's go" }));

    await waitFor(() => expect(router.push).toHaveBeenCalledWith("/welcome"));
    expect(api.state.guest).toMatchObject({ ageAttested: true });
    expect(api.calls.map((call) => `${call.method} ${call.path}`)).toEqual([
      "GET /api/guest/session",
      "GET /api/guest/csrf",
      "POST /api/guest/create-session",
      "POST /api/guest/attest-age",
    ]);
  });

  it("never puts the session or the anti-forgery token in web storage", async () => {
    useFakeApi();
    renderWithProviders(<EntryScreen />);
    await userEvent.click(await screen.findByRole("button", { name: "I'm 18+, let's go" }));
    await waitFor(() => expect(router.push).toHaveBeenCalled());

    const stored = [localStorage, sessionStorage].flatMap((storage) => Object.keys(storage).map((key) => `${key}=${storage.getItem(key)}`));
    expect(stored.join("\n")).not.toMatch(new RegExp(`${CSRF_TOKEN}|guest|session`, "i"));
  });

  it("sends a returning guest straight to the lobby", async () => {
    useFakeApi({ guest: buildGuestProfile() });
    renderWithProviders(<EntryScreen />);
    await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/lobby"));
  });

  it("sends a guest who already confirmed 18+ on to the name-and-avatar step", async () => {
    useFakeApi({ guest: buildAttestedGuest() });
    renderWithProviders(<EntryScreen />);
    await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/welcome"));
  });

  it("says so when Huddle can't be reached, and offers to try again", async () => {
    useFakeApi({ guest: null, down: true });
    renderWithProviders(<EntryScreen />);
    expect(await screen.findByRole("alert", {}, { timeout: 8000 })).toHaveTextContent("Couldn't reach Huddle");
    expect(screen.getByRole("button", { name: "Try again" })).toBeInTheDocument();
  });
});

describe("Make your guest", () => {
  it("starts with a random name and avatar, and the dice gives a new name", async () => {
    useFakeApi({ guest: buildAttestedGuest() });
    renderWithProviders(<CreateGuestScreen />);

    const nickname = await screen.findByRole("textbox", { name: "Nickname" });
    const first = (nickname as HTMLInputElement).value;
    expect(first).toMatch(/^\w+ \w+$/);
    expect(screen.getAllByRole("radio", { checked: true })).toHaveLength(1);

    await userEvent.click(screen.getByRole("button", { name: "Random nickname" }));
    expect((nickname as HTMLInputElement).value).not.toBe(first);
  });

  it("won't save a nickname under 3 characters, and says why", async () => {
    const api = useFakeApi({ guest: buildAttestedGuest() });
    renderWithProviders(<CreateGuestScreen />);
    const nickname = await screen.findByRole("textbox", { name: "Nickname" });

    await userEvent.clear(nickname);
    await userEvent.type(nickname, "Jo");
    await userEvent.click(screen.getByRole("button", { name: "Join the lobby" }));

    expect(nickname).toHaveAttribute("aria-invalid", "true");
    expect(screen.getByText("Use 3 to 20 characters")).toBeInTheDocument();
    expect(api.calls.some((call) => call.method === "PATCH")).toBe(false);
  });

  it("saves the chosen name and avatar, then opens the lobby", async () => {
    const api = useFakeApi({ guest: buildAttestedGuest() });
    renderWithProviders(<CreateGuestScreen />);
    const nickname = await screen.findByRole("textbox", { name: "Nickname" });

    await userEvent.clear(nickname);
    await userEvent.type(nickname, "Night Owl");
    await userEvent.click(screen.getByRole("tab", { name: "Animals" }));
    await userEvent.click(screen.getByRole("radio", { name: "Owl" }));
    await userEvent.click(screen.getByRole("button", { name: "Join the lobby" }));

    await waitFor(() => expect(router.push).toHaveBeenCalledWith("/lobby?joined=1"));
    expect(api.state.guest).toMatchObject({ nickname: "Night Owl", avatarId: "owl", hasCompletedOnboarding: true });
    // The screen's own "already onboarded" redirect must not race the save and drop the "You're in" note.
    expect(router.replace).not.toHaveBeenCalled();
  });

  it("sends a guest who hasn't confirmed their age back to the entry screen", async () => {
    useFakeApi({ guest: buildAttestedGuest({ ageAttested: false }) });
    renderWithProviders(<CreateGuestScreen />);
    await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/"));
  });

  it("sends the guest back to entry when save is refused for missing age attestation", async () => {
    const api = useFakeApi({ guest: buildAttestedGuest() });
    renderWithProviders(<CreateGuestScreen />);
    await screen.findByRole("textbox", { name: "Nickname" });
    api.state.guest = buildAttestedGuest({ ageAttested: false });

    await userEvent.click(screen.getByRole("button", { name: "Join the lobby" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Confirm you're 18 or older to continue.");
    await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/"));
    expect(screen.queryByText("Couldn't save your guest. Try again.")).not.toBeInTheDocument();
  });
});

describe("GuestGate", () => {
  it("lets an onboarded guest into the app", async () => {
    useFakeApi({ guest: buildGuestProfile() });
    renderWithProviders(<GuestGate>{"inside"}</GuestGate>);
    expect(await screen.findByText("inside")).toBeInTheDocument();
  });

  it("shows the restoring screen, never the app, while it checks", () => {
    useFakeApi({ guest: buildGuestProfile() });
    renderWithProviders(<GuestGate>{"inside"}</GuestGate>);
    expect(screen.getByText("Getting your spot ready")).toBeInTheDocument();
    expect(screen.queryByText("inside")).not.toBeInTheDocument();
    // A reload inside the app must not flash the 18+ entry page while the session is checked.
    expect(screen.queryByRole("heading", { name: "For adults only" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "I'm 18+, let's go" })).not.toBeInTheDocument();
    expect(screen.queryByText("Show up. Find people. Do something together.")).not.toBeInTheDocument();
  });

  it("sends a visitor with no session to the entry screen", async () => {
    useFakeApi();
    renderWithProviders(<GuestGate>{"inside"}</GuestGate>);
    await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/"));
  });

  it("sends a guest who hasn't picked a name yet to Make your guest", async () => {
    useFakeApi({ guest: buildAttestedGuest() });
    renderWithProviders(<GuestGate>{"inside"}</GuestGate>);
    await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/welcome"));
  });

  it("says the session ended when it expires while the guest is here", async () => {
    const api = useFakeApi({ guest: buildGuestProfile() });
    const queryClient = createTestQueryClient();
    renderWithProviders(<GuestGate>{"inside"}</GuestGate>, { queryClient });
    await screen.findByText("inside");

    api.state.guest = null;
    await queryClient.refetchQueries({ queryKey: guestKeys.session(GUEST_API) });
    await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/session-ended"));
  });
});

describe("Profile", () => {
  it("only lets you save once something changed, then confirms it", async () => {
    const api = useFakeApi({ guest: buildGuestProfile() });
    renderWithProviders(<GuestIdentitySettings />);

    const save = await screen.findByRole("button", { name: "Save changes" });
    expect(save).toHaveAttribute("aria-disabled", "true");

    const nickname = screen.getByRole("textbox", { name: "Nickname" });
    await userEvent.clear(nickname);
    await userEvent.type(nickname, "Brave Heron");
    expect(save).not.toHaveAttribute("aria-disabled");
    await userEvent.click(save);

    expect(await screen.findByRole("status")).toHaveTextContent("Saved");
    expect(api.state.guest?.nickname).toBe("Brave Heron");
    expect(screen.getByRole("heading", { name: "Brave Heron" })).toBeInTheDocument();
  });

  it("asks before ending the session, and Keep me here changes nothing", async () => {
    const api = useFakeApi({ guest: buildGuestProfile() });
    renderWithProviders(<GuestSessionSettings />);

    await userEvent.click(await screen.findByRole("button", { name: "End session" }));
    const dialog = screen.getByRole("alertdialog", { name: "End your guest session?" });
    expect(dialog).toHaveAccessibleDescription(/Calm Otter and this avatar go away/);

    await userEvent.click(screen.getByRole("button", { name: "Keep me here" }));
    expect(screen.queryByRole("alertdialog")).not.toBeInTheDocument();
    expect(api.calls.some((call) => call.path === "/api/guest/logout")).toBe(false);
  });

  it("ends the session on the server when confirmed, then returns to the entry screen", async () => {
    const api = useFakeApi({ guest: buildGuestProfile() });
    renderWithProviders(
      <GuestGate>
        <GuestSessionSettings />
      </GuestGate>,
    );

    await userEvent.click(await screen.findByRole("button", { name: "End session" }));
    const dialog = screen.getByRole("alertdialog");
    await userEvent.click(within(dialog).getByRole("button", { name: "End session" }));

    await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/"));
    expect(router.replace).not.toHaveBeenCalledWith("/session-ended");
    expect(api.state.guest).toBeNull();
  });
});
