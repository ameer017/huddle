import type { Metadata } from "next";
import { webBaseUrl } from "./lib.config";

/** Authenticated, invite, and session screens must not be indexed or followed. */
export const privateRobots: NonNullable<Metadata["robots"]> = { index: false, follow: false };

/** The public entry page may be indexed. */
export const publicRobots: NonNullable<Metadata["robots"]> = { index: true, follow: true };

/**
 * Paths crawlers must not fetch. robots.txt treats each value as a prefix, so `/rooms` covers
 * `/rooms` and `/rooms/…`, and `/join` covers every invitation URL.
 */
export const crawlerDisallowPaths = [
  "/lobby",
  "/activities",
  "/rooms",
  "/settings",
  "/welcome",
  "/session-ended",
  "/join",
  "/api/",
  "/hubs/",
] as const;

/** The only URLs that belong in the sitemap. */
export const publicSitemapPaths = ["/"] as const;

export function sitemapIndexUrl(origin: string = webBaseUrl): string {
  return `${origin}/sitemap.xml`;
}

export function publicSitemapUrl(path: (typeof publicSitemapPaths)[number], origin: string = webBaseUrl): string {
  return path === "/" ? origin : `${origin}${path}`;
}

/** Brand mark used on Open Graph and Twitter cards. Path is relative to metadataBase. */
export const shareImagePath = "/brand/huddle-primary.png";
export const shareImageSize = { width: 3200, height: 1100 } as const;

/** Open Graph and Twitter cards for a public page. Image paths resolve against metadataBase. */
export function shareMetadata(
  title: string,
  description: string,
  extras: { locale?: string; url?: string } = {},
): Pick<Metadata, "openGraph" | "twitter"> {
  return {
    openGraph: {
      type: "website",
      siteName: "Huddle",
      title,
      description,
      images: [{ url: shareImagePath, ...shareImageSize, alt: title }],
      ...(extras.locale ? { locale: extras.locale } : {}),
      ...(extras.url ? { url: extras.url } : {}),
    },
    twitter: {
      card: "summary_large_image",
      title,
      description,
      images: [shareImagePath],
    },
  };
}
