import type { Metadata } from "next";
import { RoomScreen } from "@/features/rooms/rooms.view";
import { getInternationalization } from "@/internationalization/internationalization.server";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getInternationalization();
  return { title: t("nav.hangouts") };
}

export default async function RoomPage({ params }: { params: Promise<{ publicId: string }> }) {
  const { publicId } = await params;
  return <RoomScreen key={publicId} publicId={publicId} />;
}
