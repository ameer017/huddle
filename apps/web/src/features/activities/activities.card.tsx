"use client";

import Image from "next/image";
import { SoonBadge } from "@/components/ui/ui.badge";
import { Card } from "@/components/ui/ui.card";
import { Icon } from "@/components/ui/ui.icon";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import type { Activity } from "./activities.catalog";

const accentTile: Record<Activity["accent"], string> = {
  blue: "bg-accent-soft text-accent",
  terracotta: "bg-warm-soft text-warm-icon",
  sand: "bg-sand-soft text-sand-icon",
};

export function ActivityCard({ activity, className, priority = false }: { activity: Activity; className?: string; priority?: boolean }) {
  const { t } = useInternationalization();
  return (
    <Card as="article" className={cx("flex flex-col gap-3 p-4 md:gap-3.5 md:p-5", className)}>
      <Image
        src={activity.art}
        alt=""
        placeholder="blur"
        priority={priority}
        sizes="(min-width: 768px) 320px, 232px"
        className="aspect-video w-full rounded-xl bg-slate object-cover md:rounded-[var(--radius-control)]"
      />
      <div className="flex items-center justify-between">
        <span className={cx("grid size-[46px] place-items-center rounded-[15px] md:size-12", accentTile[activity.accent])}>
          <Icon name={activity.icon} size={24} />
        </span>
        <SoonBadge />
      </div>
      <div>
        <h3 className="text-base font-extrabold text-fg md:text-[17px]">{t(activity.title)}</h3>
        <p className="mt-1 text-[13px] leading-relaxed text-muted md:text-sm">{t(activity.description)}</p>
      </div>
    </Card>
  );
}
