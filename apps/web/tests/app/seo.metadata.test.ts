import { beforeEach, describe, expect, it, vi } from "vitest";
import { generateMetadata as generateRootMetadata } from "@/app/layout";
import { generateMetadata as generateEntryMetadata } from "@/app/page";
import { generateMetadata as generateJoinMetadata } from "@/app/join/[token]/page";
import { generateMetadata as generateWelcomeMetadata } from "@/app/welcome/page";
import { generateMetadata as generateSessionEndedMetadata } from "@/app/session-ended/page";
import { generateMetadata as generateLobbyMetadata } from "@/app/(app)/lobby/page";
import { metadata as appLayoutMetadata } from "@/app/(app)/layout";
import { metadata as roomLayoutMetadata } from "@/app/(room)/layout";
import { webBaseUrl } from "@/lib/lib.config";

vi.mock("next/headers", () => ({
  cookies: async () => ({ get: () => undefined }),
  headers: async () => new Headers(),
}));

vi.mock("next/font/google", () => ({
  Manrope: () => ({ variable: "--font-manrope" }),
  IBM_Plex_Sans_Arabic: () => ({ variable: "--font-arabic" }),
}));

const inviteToken = "super-secret-invite-token";

beforeEach(() => {
  vi.resetModules();
});

describe("root metadata", () => {
  it("sets the public origin, title, description, and share cards", async () => {
    const metadata = await generateRootMetadata();
    expect(String(metadata.metadataBase)).toBe(`${webBaseUrl}/`);
    expect(metadata.title).toMatchObject({ default: expect.stringContaining("Huddle") });
    expect(metadata.description).toEqual(expect.any(String));
    expect(metadata.openGraph).toMatchObject({ type: "website", siteName: "Huddle" });
    expect(metadata.twitter).toMatchObject({ card: "summary_large_image" });
    expect(JSON.stringify(metadata)).not.toContain(inviteToken);
  });
});

describe("entry metadata", () => {
  it("sets canonical and share metadata on the public entry page", async () => {
    const metadata = await generateEntryMetadata({ searchParams: Promise.resolve({}) });
    expect(metadata.alternates).toMatchObject({ canonical: "/" });
    expect(metadata.robots).toMatchObject({ index: true, follow: true });
    expect(metadata.openGraph).toMatchObject({ url: "/" });
    expect(metadata.description).toEqual(expect.any(String));
    expect(JSON.stringify(metadata)).not.toContain(inviteToken);
  });

  it("keeps an invite query off the index and out of the metadata payload", async () => {
    const metadata = await generateEntryMetadata({ searchParams: Promise.resolve({ invite: inviteToken }) });
    expect(metadata.robots).toMatchObject({ index: false, follow: false });
    expect(metadata.alternates).toMatchObject({ canonical: "/" });
    expect(JSON.stringify(metadata)).not.toContain(inviteToken);
  });
});

describe("private route metadata", () => {
  it("marks guest, room, invite, welcome, and session screens noindex, nofollow", async () => {
    expect(appLayoutMetadata.robots).toMatchObject({ index: false, follow: false });
    expect(roomLayoutMetadata.robots).toMatchObject({ index: false, follow: false });
    expect((await generateLobbyMetadata()).robots).toMatchObject({ index: false, follow: false });
    expect((await generateWelcomeMetadata()).robots).toMatchObject({ index: false, follow: false });
    expect((await generateSessionEndedMetadata()).robots).toMatchObject({ index: false, follow: false });
    const join = await generateJoinMetadata();
    expect(join.robots).toMatchObject({ index: false, follow: false });
    expect(JSON.stringify(join)).not.toContain(inviteToken);
  });
});
