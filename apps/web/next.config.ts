import { dirname } from "node:path";
import { fileURLToPath } from "node:url";
import type { NextConfig } from "next";

const securityHeaders = [
  { key: "X-Content-Type-Options", value: "nosniff" },
  { key: "Referrer-Policy", value: "no-referrer" },
  { key: "X-Frame-Options", value: "DENY" },
];

const nextConfig: NextConfig = {
  reactStrictMode: true,
  poweredByHeader: false,
  async headers() {
    return [{ source: "/:path*", headers: securityHeaders }];
  },
  // apps/web has its own lockfile, separate from the repo-root one used for commit tooling.
  turbopack: { root: dirname(fileURLToPath(import.meta.url)) },
  // Keep Next's dev-only badge clear of the sidebar's developer status chip (bottom-left).
  devIndicators: { position: "bottom-right" },
};

export default nextConfig;
