import { dirname } from "node:path";
import { fileURLToPath } from "node:url";
import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  reactStrictMode: true,
  poweredByHeader: false,
  // apps/web has its own lockfile, separate from the repo-root one used for commit tooling.
  turbopack: { root: dirname(fileURLToPath(import.meta.url)) },
  // Keep Next's dev-only badge clear of the sidebar's developer status chip (bottom-left).
  devIndicators: { position: "bottom-right" },
};

export default nextConfig;
