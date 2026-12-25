import type { Metadata } from "next";
import { PageHeader } from "@/components/shell/shell.page-header";
import { ActivityCard } from "@/features/activities/activities.card";
import { activities } from "@/features/activities/activities.catalog";
import { getInternationalization } from "@/internationalization/internationalization.server";
import { privateRobots } from "@/lib/lib.seo";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getInternationalization();
  return { title: t("nav.activities"), robots: privateRobots };
}

export default async function ActivitiesPage() {
  const { t } = await getInternationalization();
  return (
    <div className="flex flex-col gap-7">
      <PageHeader title="activities.title" description="activities.description" />
      <div className="grid gap-4 sm:grid-cols-2 md:grid-cols-3 md:gap-5">
        {activities.map((activity, index) => (
          <ActivityCard key={activity.id} activity={activity} priority={index === 0} play />
        ))}
      </div>
      <p className="text-sm font-semibold text-muted">{t("activities.orRoom")}</p>
    </div>
  );
}
