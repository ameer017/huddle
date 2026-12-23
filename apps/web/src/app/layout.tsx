import type { Metadata, Viewport } from "next";
import { IBM_Plex_Sans_Arabic, Manrope } from "next/font/google";
import type { ReactNode } from "react";
import { AppShell } from "@/components/shell/shell.app";
import { themeBootScript } from "@/features/theme/theme.preference";
import { InternationalizationProvider } from "@/internationalization/internationalization.provider";
import { getInternationalization } from "@/internationalization/internationalization.server";
import { QueryProvider } from "@/lib/lib.query-provider";
import "./globals.css";

const manrope = Manrope({
  subsets: ["latin", "latin-ext"],
  variable: "--font-manrope",
  display: "swap",
});

// Manrope has no Arabic letters. This covers them; the browser only downloads it when Arabic text is on the page.
const arabic = IBM_Plex_Sans_Arabic({
  subsets: ["arabic"],
  weight: ["400", "500", "600", "700"],
  variable: "--font-arabic",
  display: "swap",
  preload: false,
});

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getInternationalization();
  return {
    title: { default: t("meta.title"), template: "%s · Huddle" },
    description: t("meta.description"),
  };
}

export const viewport: Viewport = {
  width: "device-width",
  initialScale: 1,
  viewportFit: "cover",
  themeColor: [
    { media: "(prefers-color-scheme: light)", color: "#f3f0e9" },
    { media: "(prefers-color-scheme: dark)", color: "#191d21" },
  ],
};

export default async function RootLayout({ children }: { children: ReactNode }) {
  const { locale, dir, messages, t } = await getInternationalization();
  return (
    <html lang={locale} dir={dir} className={`${manrope.variable} ${arabic.variable}`} suppressHydrationWarning>
      <head>
        {/* Sets data-theme before first paint so the page never flashes the wrong theme. */}
        <script dangerouslySetInnerHTML={{ __html: themeBootScript }} />
      </head>
      <body>
        <a
          href="#main"
          className="sr-only focus:not-sr-only focus:fixed focus:start-4 focus:top-4 focus:z-[60] focus:rounded-xl focus:bg-surface focus:px-4 focus:py-3 focus:font-bold focus:text-fg focus:shadow-pop"
        >
          {t("common.skipToContent")}
        </a>
        <QueryProvider>
          <InternationalizationProvider locale={locale} messages={messages}>
            <AppShell>{children}</AppShell>
          </InternationalizationProvider>
        </QueryProvider>
      </body>
    </html>
  );
}
