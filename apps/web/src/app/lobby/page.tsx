import type { Metadata } from "next";
import { PageHeader } from "@/components/shell/shell.page-header";
import { ActivitiesRail } from "@/features/lobby/lobby.activities-rail";
import { CommunitiesTeaser } from "@/features/lobby/lobby.communities-teaser";
import { HangoutRooms } from "@/features/lobby/lobby.hangout-rooms";
import { PeopleOnline } from "@/features/lobby/lobby.people-online";
import { QuickMatchCard } from "@/features/lobby/lobby.quick-match";
import { getInternationalization } from "@/internationalization/internationalization.server";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getInternationalization();
  return { title: t("nav.discover") };
}

export default function LobbyPage() {
  return (
    <div className="flex flex-col gap-7">
      <PageHeader eyebrow="lobby.eyebrow" title="lobby.title" description="lobby.description" />
      <QuickMatchCard />
      <div className="flex flex-col gap-7 md:grid md:grid-cols-2 md:gap-5">
        <PeopleOnline />
        <HangoutRooms />
      </div>
      <ActivitiesRail />
      <CommunitiesTeaser />
    </div>
  );
}
