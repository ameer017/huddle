import type { Metadata } from "next";
import { PageHeader } from "@/components/shell/shell.page-header";
import { ActivityCard } from "@/features/activities/activities.card";
import { activities } from "@/features/activities/activities.catalog";

export const metadata: Metadata = { title: "Activities" };

export default function ActivitiesPage() {
  return (
    <div className="flex flex-col gap-7">
      <PageHeader title="Activities" description="Quick games to play with people you've just met, or friends you bring along. They open soon." />
      <div className="grid gap-4 sm:grid-cols-2 md:grid-cols-3 md:gap-5">
        {activities.map((activity, index) => (
          <ActivityCard key={activity.id} activity={activity} priority={index === 0} />
        ))}
      </div>
    </div>
  );
}
