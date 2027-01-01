import { describe, expect, it } from "vitest";
import { buildContentSecurityPolicy, resolveApiOrigin } from "@/lib/lib.csp";
import nextConfig from "../../next.config";
import { proxy } from "@/proxy";
import { NextRequest } from "next/server";

const nonce = "test-nonce-value";

describe("buildContentSecurityPolicy", () => {
  it("covers the Next.js app, API origin, and SignalR without unsafe-eval in production", () => {
    const policy = buildContentSecurityPolicy({
      nonce,
      isDev: false,
      apiBaseUrl: "https://api-huddle.fly.dev",
      webBaseUrl: "https://huddle-sphere.netlify.app",
    });

    expect(policy).toContain(`script-src 'self' 'nonce-${nonce}' 'strict-dynamic'`);
    expect(policy).toContain("connect-src 'self' https://api-huddle.fly.dev wss://api-huddle.fly.dev");
    expect(policy).toContain("frame-ancestors 'none'");
    expect(policy).toContain("object-src 'none'");
    expect(policy).toContain("upgrade-insecure-requests");
    expect(policy).not.toContain("unsafe-eval");
    expect(policy).not.toMatch(/script-src[^;]*unsafe-inline/);
  });

  it("does not upgrade HTTP local production previews to HTTPS", () => {
    const policy = buildContentSecurityPolicy({
      nonce,
      isDev: false,
      apiBaseUrl: "https://localhost:5001",
      webBaseUrl: "http://localhost:3000",
    });

    expect(policy).not.toContain("upgrade-insecure-requests");
    expect(policy).not.toContain("unsafe-eval");
  });

  it("allows unsafe-eval only in development, where React uses eval for debugging", () => {
    const policy = buildContentSecurityPolicy({
      nonce,
      isDev: true,
      apiBaseUrl: "http://localhost:5001",
    });

    expect(policy).toContain("unsafe-eval");
    expect(policy).toContain("connect-src 'self' http://localhost:5001 ws://localhost:5001");
    expect(policy).not.toContain("upgrade-insecure-requests");
  });

  it("fails if a nonce is missing", () => {
    expect(() => buildContentSecurityPolicy({ nonce: "  ", isDev: false })).toThrow(/nonce/i);
  });
});

describe("resolveApiOrigin", () => {
  it("falls back to the local API when the configured value is missing or invalid", () => {
    expect(resolveApiOrigin("")).toBe("http://localhost:5001");
    expect(resolveApiOrigin("not-a-url")).toBe("http://localhost:5001");
    expect(resolveApiOrigin("ftp://api.example")).toBe("http://localhost:5001");
    expect(resolveApiOrigin("https://api-huddle.fly.dev/hubs")).toBe("https://api-huddle.fly.dev");
  });
});

describe("proxy", () => {
  it("sets a Content Security Policy on the response", () => {
    const response = proxy(new NextRequest("http://localhost:3000/"));
    const policy = response.headers.get("Content-Security-Policy");

    expect(policy).toBeTruthy();
    expect(policy).toContain("frame-ancestors 'none'");
    expect(policy).toContain("strict-dynamic");
    expect(policy).toMatch(/nonce-[A-Za-z0-9+/=]+/);
    if (process.env.NODE_ENV !== "development") {
      expect(policy).not.toContain("unsafe-eval");
    }
  });
});

describe("next security headers", () => {
  it("keeps content-type, referrer, and frame protections on web responses", async () => {
    const headers = await nextConfig.headers?.();
    const values = Object.fromEntries((headers?.[0]?.headers ?? []).map((header) => [header.key, header.value]));

    expect(values["X-Content-Type-Options"]).toBe("nosniff");
    expect(values["Referrer-Policy"]).toBe("no-referrer");
    expect(values["X-Frame-Options"]).toBe("DENY");
  });
});
