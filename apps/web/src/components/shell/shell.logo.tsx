"use client";

import Image from "next/image";
import Link from "next/link";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";

/** The brand pack in public/brand: full logo 1840×429, icon 1280×1272 (trimmed to the artwork). */
const LOGO_RATIO = 1840 / 429;
const ICON_RATIO = 1280 / 1272;

/**
 * Light and dark artwork, one shown at a time by the theme (`.theme-light-only` / `.theme-dark-only` in globals.css).
 * `dark` forces the dark-mode artwork, for the deep slate brand panel.
 */
function Themed({ light, dark, width, height, forceDark, priority }: { light: string; dark: string; width: number; height: number; forceDark: boolean; priority?: boolean }) {
  // Scales down (keeping its shape) when its row is tight, such as the phone header with the Dev chip on.
  const fit = "h-auto max-w-full";
  if (forceDark) return <Image src={dark} alt="" width={width} height={height} priority={priority} className={fit} />;
  return (
    <>
      <Image src={light} alt="" width={width} height={height} priority={priority} className={cx(fit, "theme-light-only")} />
      <Image src={dark} alt="" width={width} height={height} priority={priority} className={cx(fit, "theme-dark-only")} />
    </>
  );
}

/** The Huddle mark on its own (two people, sharing). */
export function LogoMark({ size = 30, onSlate = false }: { size?: number; onSlate?: boolean }) {
  return (
    <span aria-hidden="true" className="inline-flex shrink-0">
      <Themed light="/brand/huddle-icon-light.png" dark="/brand/huddle-icon-dark.png" width={Math.round(size * ICON_RATIO)} height={size} forceDark={onSlate} />
    </span>
  );
}

/** The full logo: mark and wordmark. */
export function LogoFull({ height = 30, onSlate = false, className }: { height?: number; onSlate?: boolean; className?: string }) {
  return (
    <span dir="ltr" className={cx("inline-flex min-w-0", className)}>
      <Themed light="/brand/huddle-logo-light.png" dark="/brand/huddle-logo-dark.png" width={Math.round(height * LOGO_RATIO)} height={height} forceDark={onSlate} priority />
    </span>
  );
}

export function Logo() {
  const { t } = useInternationalization();
  return (
    <Link href="/lobby" className="inline-flex min-h-11 min-w-0 items-center rounded-xl" aria-label={t("common.goHome")}>
      <LogoFull />
    </Link>
  );
}
