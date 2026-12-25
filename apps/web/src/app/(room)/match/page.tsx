import type { Metadata } from "next";
import { MatchScreen } from "@/features/matchmaking/matchmaking.screen";
import { getInternationalization } from "@/internationalization/internationalization.server";
import { privateRobots } from "@/lib/lib.seo";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getInternationalization();
  return { title: t("matchmaking.title"), robots: privateRobots };
}

export default async function MatchPage({ searchParams }: { searchParams: Promise<{ new?: string }> }) {
  const { new: fresh } = await searchParams;
  return <MatchScreen fresh={fresh === "1"} />;
}
