"use client";

import type { ReactNode } from "react";
import { LogoMark } from "@/components/shell/shell.logo";
import { ThemeToggle } from "@/features/theme/theme.toggle";
import { LanguageMenu } from "@/internationalization/internationalization.language-control";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import { GuestAvatar } from "./guest.avatar";
import type { AvatarId } from "./guest.avatars";

type Spot = { id: AvatarId; size: number; x: number; y: number };

/** A loose huddle of faces. Positions are a percentage of the box; sizes are pixels at full width. */
const clusters: Record<"compact" | "wide", { width: number; height: number; spots: Spot[] }> = {
  compact: {
    width: 300,
    height: 190,
    spots: [
      { id: "owl", size: 58, x: 8, y: 12 },
      { id: "drop", size: 44, x: 34, y: 0 },
      { id: "bunny", size: 54, x: 72, y: 6 },
      { id: "cloud", size: 50, x: 0, y: 56 },
      { id: "fox", size: 88, x: 35, y: 32 },
      { id: "bot", size: 56, x: 78, y: 50 },
      { id: "moon", size: 42, x: 22, y: 78 },
    ],
  },
  wide: {
    width: 480,
    height: 300,
    spots: [
      { id: "owl", size: 84, x: 14, y: 10 },
      { id: "drop", size: 60, x: 54, y: 0 },
      { id: "bunny", size: 78, x: 73, y: 7 },
      { id: "cloud", size: 72, x: 4, y: 53 },
      { id: "fox", size: 120, x: 40, y: 23 },
      { id: "bot", size: 80, x: 79, y: 50 },
      { id: "moon", size: 58, x: 25, y: 70 },
      { id: "star", size: 54, x: 69, y: 80 },
    ],
  },
};

/** Decoration only: these are the avatars you can pick, not people who are online. */
export function AvatarCluster({ variant, onSlate = false, className }: { variant: "compact" | "wide"; onSlate?: boolean; className?: string }) {
  const { width, height, spots } = clusters[variant];
  return (
    <div aria-hidden="true" className={cx("relative mx-auto w-full", className)} style={{ maxWidth: width, aspectRatio: `${width} / ${height}` }}>
      {spots.map((spot) => (
        <span
          key={spot.id}
          className={cx("absolute rounded-full", onSlate ? "shadow-[0_0_0_5px_var(--color-slate)]" : "shadow-[0_0_0_4px_var(--color-bg)]")}
          style={{ left: `${spot.x}%`, top: `${spot.y}%`, width: `${(spot.size / width) * 100}%` }}
        >
          <GuestAvatar avatarId={spot.id} size={spot.size} decorative className="!h-auto !w-full [&_img]:h-auto [&_img]:w-full" />
        </span>
      ))}
    </div>
  );
}

/** Desktop only: the slate panel beside the entry flow. */
function BrandPanel() {
  const { t } = useInternationalization();
  return (
    <section aria-hidden="true" className="hidden flex-col justify-between gap-10 bg-slate px-16 py-12 text-cream md:flex">
      <div className="flex items-center gap-3">
        <LogoMark size={34} onSlate />
        <span className="text-2xl font-extrabold tracking-[-0.02em]" dir="ltr">
          huddle
        </span>
      </div>
      <AvatarCluster variant="wide" onSlate className="mx-0" />
      <div className="max-w-[520px]">
        <p className="text-[52px] font-extrabold leading-[1.05] tracking-[-0.035em]">{t("guest.entry.title")}</p>
        <p className="mt-4 text-lg leading-relaxed opacity-85">{t("guest.brand.description")}</p>
      </div>
      <p className="text-[13px] opacity-75">{t("guest.brand.footnote")}</p>
    </section>
  );
}

/**
 * Full-screen frame for the screens before the app: entry, make your guest, restoring and ended.
 * Phone: the screen fills the viewport. Desktop: the brand panel on the start side, the screen in a card.
 */
export function GuestFrame({ children }: { children: ReactNode }) {
  return (
    <div className="min-h-dvh bg-bg md:grid md:grid-cols-[minmax(0,1.1fr)_minmax(0,1fr)]">
      <BrandPanel />
      <div className="flex min-h-dvh flex-col md:items-center md:justify-center md:p-8">
        <main id="main" className="flex w-full flex-1 flex-col md:max-w-[440px] md:flex-none md:overflow-hidden md:rounded-[28px] md:border md:border-line md:shadow-pop">
          {children}
        </main>
      </div>
    </div>
  );
}

/** Top row of a guest screen: something on the start side (logo or back), language and appearance on the end side. */
export function GuestTopBar({ start }: { start: ReactNode }) {
  return (
    <div className="flex items-center justify-between pb-1 ps-5 pe-3 pt-[max(env(safe-area-inset-top),14px)] md:pt-4">
      {start}
      <div className="flex items-center gap-0.5">
        <LanguageMenu compact />
        <ThemeToggle />
      </div>
    </div>
  );
}

export function GuestBrand() {
  return (
    <span className="inline-flex min-h-11 items-center gap-2.5">
      <LogoMark />
      <span className="text-[22px] font-extrabold tracking-[-0.03em] text-fg" dir="ltr">
        huddle
      </span>
    </span>
  );
}
