import type { Metadata } from "next";
import { EntryScreen } from "@/features/guest/guest.entry";
import { getInternationalization } from "@/internationalization/internationalization.server";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getInternationalization();
  return { title: { absolute: t("meta.title") } };
}

/** The front door. A returning guest is sent straight on to the lobby. */
export default function Home() {
  return <EntryScreen />;
}
