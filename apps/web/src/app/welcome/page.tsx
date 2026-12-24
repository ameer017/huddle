import type { Metadata } from "next";
import { CreateGuestScreen } from "@/features/guest/guest.create";
import { getInternationalization } from "@/internationalization/internationalization.server";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getInternationalization();
  return { title: t("guest.create.title") };
}

export default function WelcomePage() {
  return <CreateGuestScreen />;
}
