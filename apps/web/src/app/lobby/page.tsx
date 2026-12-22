import type { Metadata } from "next";
import { PageHeader } from "@/components/shell/shell.page-header";
import { ActivitiesRail } from "@/features/lobby/lobby.activities-rail";
import { CommunitiesTeaser } from "@/features/lobby/lobby.communities-teaser";
import { HangoutRooms } from "@/features/lobby/lobby.hangout-rooms";
import { PeopleOnline } from "@/features/lobby/lobby.people-online";
import { QuickMatchCard } from "@/features/lobby/lobby.quick-match";

export const metadata: Metadata = { title: "Discover" };

export default function LobbyPage() {
  return (
    <div className="flex flex-col gap-7">
      <PageHeader
        eyebrow="Welcome to Huddle"
        title="Find your people."
        description="Jump into a match, drop into a room, or see who's around. No account needed."
      />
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
