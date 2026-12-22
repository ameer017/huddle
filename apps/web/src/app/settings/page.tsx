import type { Metadata } from "next";
import { PageHeader } from "@/components/shell/shell.page-header";
import { Card } from "@/components/ui/ui.card";
import { EmptyState } from "@/components/ui/ui.empty-state";
import { Icon } from "@/components/ui/ui.icon";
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
      <Card as="section" aria-labelledby="identity" className="p-[18px] md:p-[22px]">
        <h2 id="identity" className="sr-only">
          {t("profile.identity")}
        </h2>
        <EmptyState
          visual={
            <span className="grid size-14 place-items-center rounded-full border-[1.5px] border-dashed border-line-strong bg-elevated text-muted">
              <Icon name="profile" size={26} strokeWidth={1.8} />
            </span>
          }
          title={t("profile.identityTitle")}
          description={t("profile.identityDescription")}
        />
      </Card>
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
    </div>
  );
}
