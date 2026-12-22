import type { Metadata } from "next";
import { PageHeader } from "@/components/shell/shell.page-header";
import { Card } from "@/components/ui/ui.card";
import { EmptyState } from "@/components/ui/ui.empty-state";
import { Icon } from "@/components/ui/ui.icon";
import { ThemePreferenceControl } from "@/features/theme/theme.preference-control";

export const metadata: Metadata = { title: "Profile" };

export default function SettingsPage() {
  return (
    <div className="flex flex-col gap-7 md:max-w-xl">
      <PageHeader title="Profile" description="Your guest identity and preferences. No account needed." />
      <Card as="section" aria-labelledby="identity" className="p-[18px] md:p-[22px]">
        <h2 id="identity" className="sr-only">
          Guest identity
        </h2>
        <EmptyState
          visual={
            <span className="grid size-14 place-items-center rounded-full border-[1.5px] border-dashed border-line-strong bg-elevated text-muted">
              <Icon name="profile" size={26} strokeWidth={1.8} />
            </span>
          }
          title="Nickname and avatar come next"
          description="Soon you'll pick a nickname and avatar when you arrive, no email or password."
        />
      </Card>
      <Card as="section" aria-labelledby="appearance" className="flex flex-col gap-4 p-[18px] md:p-[22px]">
        <div>
          <h2 id="appearance" className="text-lg font-extrabold text-fg">
            Appearance
          </h2>
          <p className="mt-0.5 text-sm text-muted">Saved on this device.</p>
        </div>
        <ThemePreferenceControl labelledBy="appearance" />
      </Card>
    </div>
  );
}
