import type { Metadata } from "next";
import { PageHeader } from "@/components/shell/shell.page-header";
import { Card } from "@/components/ui/ui.card";
import { GuestIdentitySettings, GuestSessionSettings } from "@/features/guest/guest.profile-settings";
import { ThemePreferenceControl } from "@/features/theme/theme.preference-control";
import { LanguageControl } from "@/internationalization/internationalization.language-control";
import { getInternationalization } from "@/internationalization/internationalization.server";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getInternationalization();
  return { title: t("nav.profile") };
}

export default async function SettingsPage() {
  const { t } = await getInternationalization();
  return (
    <div className="flex flex-col gap-7 md:max-w-xl">
      <PageHeader title="profile.title" description="profile.description" />
      <GuestIdentitySettings />
      <Card as="section" aria-labelledby="appearance" className="flex flex-col gap-4 p-[18px] md:p-[22px]">
        <div>
          <h2 id="appearance" className="text-lg font-extrabold text-fg">
            {t("profile.appearance")}
          </h2>
          <p className="mt-0.5 text-sm text-muted">{t("profile.savedOnDevice")}</p>
        </div>
        <ThemePreferenceControl labelledBy="appearance" />
      </Card>
      <Card as="section" aria-labelledby="language" className="flex flex-col gap-4 p-[18px] md:p-[22px]">
        <div>
          <h2 id="language" className="text-lg font-extrabold text-fg">
            {t("profile.language")}
          </h2>
          <p className="mt-0.5 text-sm text-muted">{t("profile.savedOnDevice")}</p>
        </div>
        <LanguageControl labelledBy="language" />
      </Card>
      <GuestSessionSettings />
    </div>
  );
}
