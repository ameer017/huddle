import type { Metadata } from "next";
import { ActivitiesRail } from "@/features/lobby/lobby.activities-rail";
import { CommunitiesTeaser } from "@/features/lobby/lobby.communities-teaser";
import { HangoutRooms } from "@/features/lobby/lobby.hangout-rooms";
import { PeopleOnline } from "@/features/lobby/lobby.people-online";
import { QuickMatchCard } from "@/features/lobby/lobby.quick-match";
import { LobbyWelcome } from "@/features/lobby/lobby.welcome";
import { getInternationalization } from "@/internationalization/internationalization.server";
import { privateRobots } from "@/lib/lib.seo";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getInternationalization();
  return { title: t("nav.discover"), robots: privateRobots };
}

export default async function LobbyPage({ searchParams }: { searchParams: Promise<{ joined?: string }> }) {
  const { joined } = await searchParams;
  return (
    <div className="flex flex-col gap-7">
      <LobbyWelcome justJoined={joined === "1"} />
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
