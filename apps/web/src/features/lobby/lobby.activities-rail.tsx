"use client";

import Link from "next/link";
import { SectionHeader } from "@/components/ui/ui.section-header";
import { ActivityCard } from "@/features/activities/activities.card";
import { activities } from "@/features/activities/activities.catalog";
import { useInternationalization } from "@/internationalization/internationalization.provider";

/** Horizontal rail on phones, three-column grid from md up. */
export function ActivitiesRail() {
  const { t } = useInternationalization();
  return (
    <section aria-labelledby="lobby-activities" className="flex flex-col gap-3 md:gap-3.5">
      <SectionHeader
        id="lobby-activities"
        title={t("lobby.activities.title")}
        aside={
          <Link href="/activities" className="inline-flex min-h-11 items-center text-sm font-bold text-accent hover:underline">
            {t("lobby.activities.seeAll")}
          </Link>
        }
      />
      <div className="scrollbar-none -mx-5 flex gap-3 overflow-x-auto px-5 pb-1 md:mx-0 md:grid md:grid-cols-3 md:gap-5 md:overflow-visible md:px-0">
        {activities.map((activity) => (
          <ActivityCard key={activity.id} activity={activity} className="w-[232px] shrink-0 md:w-auto" />
        ))}
      </div>
    </section>
  );
}
