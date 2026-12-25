import type { Metadata } from "next";
import { SessionEndedScreen } from "@/features/guest/guest.status-screens";
import { getInternationalization } from "@/internationalization/internationalization.server";
import { privateRobots } from "@/lib/lib.seo";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getInternationalization();
  return { title: t("guest.ended.title"), robots: privateRobots };
}

export default function SessionEndedPage() {
  return <SessionEndedScreen />;
}
