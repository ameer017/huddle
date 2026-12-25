import { describe, expect, it } from "vitest";
import { isDevStatusEnabled, resolveWebBaseUrl } from "@/lib/lib.config";

describe("isDevStatusEnabled", () => {
  it("is on in development and off in production unless overridden", () => {
    expect(isDevStatusEnabled(undefined, "development")).toBe(true);
    expect(isDevStatusEnabled(undefined, "production")).toBe(false);
    expect(isDevStatusEnabled("true", "production")).toBe(true);
    expect(isDevStatusEnabled("false", "development")).toBe(false);
  });
});

describe("resolveWebBaseUrl", () => {
  it("returns a usable origin for metadata and crawler files", () => {
    expect(resolveWebBaseUrl("https://huddle.example")).toBe("https://huddle.example");
  });
});
