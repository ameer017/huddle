import type { Metadata } from "next";
import { JoinInviteScreen } from "@/features/rooms/rooms.join";
import { getInternationalization } from "@/internationalization/internationalization.server";
import { privateRobots } from "@/lib/lib.seo";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getInternationalization();
  // The invite is in this page's address, so it must never be sent on to other sites.
  return { title: t("rooms.invitation.title"), referrer: "no-referrer", robots: privateRobots };
}

export default async function JoinPage({ params }: { params: Promise<{ token: string }> }) {
  const { token } = await params;
  return <JoinInviteScreen token={decodeURIComponent(token)} />;
}
