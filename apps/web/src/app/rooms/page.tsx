import type { Metadata } from "next";
import { PageHeader } from "@/components/shell/shell.page-header";
import { HangoutRooms } from "@/features/lobby/lobby.hangout-rooms";
import { getInternationalization } from "@/internationalization/internationalization.server";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getInternationalization();
  return { title: t("nav.hangouts") };
}

export default function RoomsPage() {
  return (
    <div className="flex flex-col gap-7">
      <PageHeader title="rooms.title" description="rooms.description" />
      <div className="md:max-w-xl">
        <HangoutRooms />
      </div>
    </div>
  );
}
