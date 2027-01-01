import { readdirSync } from "node:fs";
import { join, relative } from "node:path";
import { describe, expect, it } from "vitest";
import { navItems } from "@/components/shell/nav.items";

const appDir = join(__dirname, "..", "..", "src", "app");
const laterSurfaces = /(?:^|\/)(?:communities|community|register|signup|sign-up|login|account|accounts|users)(?:\/|$)/i;

function listPages(dir: string): string[] {
  return readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) return listPages(path);
    return entry.name === "page.tsx" ? [relative(appDir, path)] : [];
  });
}

describe("MVP scope", () => {
  it("keeps communities and persistent accounts off the App Router", () => {
    const pages = listPages(appDir);
    expect(pages.length).toBeGreaterThan(0);
    expect(pages.filter((page) => laterSurfaces.test(page))).toEqual([]);
  });

  it("keeps Communities as a disabled nav placeholder", () => {
    const communities = navItems.find((item) => item.id === "communities");
    expect(communities?.href).toBeNull();
  });
});
