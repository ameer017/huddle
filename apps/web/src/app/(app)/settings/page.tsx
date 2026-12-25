import type { Metadata } from "next";
import { PageHeader } from "@/components/shell/shell.page-header";
import { GuestIdentitySettings, GuestSessionSettings } from "@/features/guest/guest.profile-settings";
import { getInternationalization } from "@/internationalization/internationalization.server";
import { privateRobots } from "@/lib/lib.seo";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getInternationalization();
  return { title: t("nav.profile"), robots: privateRobots };
}

export default function SettingsPage() {
  return (
    <div className="flex flex-col gap-7 md:max-w-xl">
      <PageHeader title="profile.title" description="profile.description" />
      <GuestIdentitySettings />
      <GuestSessionSettings />
    </div>
  );
}
