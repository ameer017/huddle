"use client";

import type { ReactNode } from "react";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";

type Tone = "neutral" | "feature" | "plain";

const tones: Record<Tone, string> = {
  neutral: "bg-elevated px-2.5 text-muted",
  feature: "bg-sand px-2.5 text-slate",
  plain: "bg-transparent px-0 text-muted",
};

export function Badge({ children, tone = "neutral", className }: { children: ReactNode; tone?: Tone; className?: string }) {
  return (
    <span
      className={cx(
        "inline-flex shrink-0 items-center rounded-full py-1 text-[11px] font-extrabold uppercase leading-none tracking-[0.05em]",
        tones[tone],
        className,
      )}
    >
      {children}
    </span>
  );
}

export function SoonBadge({ tone, className }: { tone?: Tone; className?: string }) {
  const { t } = useInternationalization();
  return (
    <Badge tone={tone} className={className}>
      {t("common.soon")}
    </Badge>
  );
}
