import type { MetadataRoute } from "next";
import { publicSitemapPaths, publicSitemapUrl } from "@/lib/lib.seo";

export default function sitemap(): MetadataRoute.Sitemap {
  return publicSitemapPaths.map((path) => ({
    url: publicSitemapUrl(path),
    changeFrequency: "weekly",
    priority: 1,
  }));
}
