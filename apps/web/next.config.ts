import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  reactStrictMode: true,
  poweredByHeader: false,
  // Keep Next's dev-only badge clear of the sidebar's developer status chip (bottom-left).
  devIndicators: { position: "bottom-right" },
};

export default nextConfig;
