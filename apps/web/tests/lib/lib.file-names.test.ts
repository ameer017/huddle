import { readdirSync } from "node:fs";
import { join, relative } from "node:path";
import { describe, expect, it } from "vitest";

/**
 * Team convention: source files are named `<domain>.<name>`, lowercase, with hyphens inside a segment
 * (`health.fetch.ts`, `health.dev-status-chip.tsx`). Tests add `.test` before the extension.
 * Next.js route files (page.tsx, layout.tsx, icon.svg…) keep the names the framework requires.
 */
const SOURCE = /^[a-z0-9]+(?:-[a-z0-9]+)*\.[a-z0-9]+(?:-[a-z0-9]+)*(?:\.test)?\.tsx?$/;
const ASSET = /^[a-z0-9]+(?:-[a-z0-9]+)*\.(?:jpg|jpeg|png|webp|svg|avif)$/;
const NEXT_RESERVED = /^(?:page|layout|loading|error|global-error|not-found|template|default|route|icon|apple-icon|opengraph-image|twitter-image|sitemap|robots|manifest|globals)\.(?:tsx?|svg|png|ico|css)$/;
const TEST_FILE = /\.test\.tsx?$/;

const appDir = join(__dirname, "..", "..");
const srcDir = join(appDir, "src");
const testsDir = join(appDir, "tests");

function listFiles(dir: string): string[] {
  return readdirSync(dir, { withFileTypes: true }).flatMap((entry) =>
    entry.isDirectory() ? listFiles(join(dir, entry.name)) : [join(dir, entry.name)],
  );
}

function offenders(dir: string): string[] {
  return listFiles(dir)
    .map((file) => relative(dir, file))
    .filter((path) => {
      const name = path.split("/").pop()!;
      if (path.startsWith("app/") && NEXT_RESERVED.test(name)) return false;
      if (path === "proxy.ts") return false;
      return !SOURCE.test(name) && !ASSET.test(name);
    });
}

describe("file names", () => {
  it("follow the <domain>.<name> convention in src/", () => {
    expect(offenders(srcDir)).toEqual([]);
  });

  it("follow the <domain>.<name> convention in tests/", () => {
    expect(offenders(testsDir)).toEqual([]);
  });
});

describe("test location", () => {
  it("keeps every test suite in tests/, not next to the code", () => {
    const misplaced = listFiles(srcDir)
      .map((file) => relative(appDir, file))
      .filter((path) => TEST_FILE.test(path));
    expect(misplaced).toEqual([]);
  });
});
