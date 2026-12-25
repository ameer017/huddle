import type { Metadata } from "next";
import { HangoutsScreen } from "@/features/rooms/rooms.hangouts";
import { getInternationalization } from "@/internationalization/internationalization.server";
import { privateRobots } from "@/lib/lib.seo";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getInternationalization();
  return { title: t("nav.hangouts"), robots: privateRobots };
}

export default function RoomsPage() {
  return <HangoutsScreen />;
}
