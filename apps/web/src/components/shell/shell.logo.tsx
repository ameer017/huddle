"use client";

import Link from "next/link";
import { useInternationalization } from "@/internationalization/internationalization.provider";

/** Paths from the brand pack (public/brand/huddle-icon.svg), cropped to the mark so it sits flush. */
const BODY =
  "M20,148V91Q20,59 50,59Q68,59 82,77L90,87L98,77Q112,59 130,59Q160,59 160,91V148Q160,164 144,164H130Q114,164 114,148V119L99,134Q90,143 81,134L66,119V148Q66,164 50,164H36Q20,164 20,148Z";

/** The Huddle mark. Colours come from theme tokens, so it reads on both light and dark backgrounds. */
export function LogoMark({ size = 30, onSlate = false }: { size?: number; onSlate?: boolean }) {
  // On the deep slate brand panel the mark is cream in both themes.
  const body = onSlate ? "fill-cream" : "fill-logo";
  const accent = onSlate ? "fill-[#8aa1b8]" : "fill-logo-accent";
  return (
    <svg width={size} height={size} viewBox="16 2 148 166" aria-hidden="true" focusable="false">
      <circle cx="50" cy="27" r="21" className={body} />
      <circle cx="130" cy="27" r="21" className={accent} />
      <path d={BODY} className={body} />
    </svg>
  );
}

export function Logo() {
  const { t } = useInternationalization();
  return (
    <Link href="/lobby" className="inline-flex min-h-11 items-center gap-2.5 rounded-xl" aria-label={t("common.goHome")}>
      <LogoMark />
      <span className="text-[22px] font-extrabold tracking-[-0.03em] text-fg" dir="ltr">
        huddle
      </span>
    </Link>
  );
}
