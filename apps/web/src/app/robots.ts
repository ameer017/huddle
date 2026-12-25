import type { MetadataRoute } from "next";
import { crawlerDisallowPaths, sitemapIndexUrl } from "@/lib/lib.seo";

export default function robots(): MetadataRoute.Robots {
  return {
    rules: {
      userAgent: "*",
      allow: "/",
      disallow: [...crawlerDisallowPaths],
    },
    sitemap: sitemapIndexUrl(),
  };
}
