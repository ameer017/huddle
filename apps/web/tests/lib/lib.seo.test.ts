import { describe, expect, it } from "vitest";
import robots from "@/app/robots";
import sitemap from "@/app/sitemap";
import { resolveWebBaseUrl, webBaseUrl } from "@/lib/lib.config";
import { crawlerDisallowPaths, publicSitemapPaths, shareMetadata, sitemapIndexUrl } from "@/lib/lib.seo";

const inviteToken = "invite-token-must-never-leak";

describe("resolveWebBaseUrl", () => {
  it("uses the configured origin and drops a trailing slash or path", () => {
    expect(resolveWebBaseUrl("https://huddle.example/")).toBe("https://huddle.example");
    expect(resolveWebBaseUrl("  http://localhost:3000/app  ")).toBe("http://localhost:3000");
  });

  it("falls back to local development when the value is missing or not an http(s) URL", () => {
    expect(resolveWebBaseUrl(undefined)).toBe("http://localhost:3000");
    expect(resolveWebBaseUrl("")).toBe("http://localhost:3000");
    expect(resolveWebBaseUrl("not-a-url")).toBe("http://localhost:3000");
    expect(resolveWebBaseUrl("ftp://huddle.example")).toBe("http://localhost:3000");
  });
});

describe("robots", () => {
  it("allows the entry page, blocks private paths, and points at the sitemap", () => {
    const policy = robots();
    expect(policy.rules).toMatchObject({ userAgent: "*", allow: "/" });
    expect(policy.rules).toEqual(
      expect.objectContaining({
        disallow: expect.arrayContaining(["/lobby", "/activities", "/rooms", "/settings", "/welcome", "/session-ended", "/join", "/api/", "/hubs/"]),
      }),
    );
    expect(policy.sitemap).toBe(sitemapIndexUrl());
    expect(JSON.stringify(policy)).not.toContain(inviteToken);
    expect(crawlerDisallowPaths.join(" ")).not.toMatch(/token|invite=/i);
  });
});

describe("sitemap", () => {
  it("lists only the public entry page", () => {
    const entries = sitemap();
    expect(publicSitemapPaths).toEqual(["/"]);
    expect(entries).toHaveLength(1);
    expect(entries[0]?.url).toBe(webBaseUrl);
    expect(JSON.stringify(entries)).not.toContain("/join");
    expect(JSON.stringify(entries)).not.toContain("/rooms");
    expect(JSON.stringify(entries)).not.toContain(inviteToken);
  });
});

describe("shareMetadata", () => {
  it("sets Open Graph and Twitter cards without putting invite tokens in the payload", () => {
    const metadata = shareMetadata("Huddle", "Meet people", { url: "/" });
    expect(metadata.openGraph).toMatchObject({ type: "website", url: "/", title: "Huddle" });
    expect(metadata.twitter).toMatchObject({ card: "summary_large_image", title: "Huddle" });
    expect(JSON.stringify(metadata)).not.toContain(inviteToken);
  });
});
