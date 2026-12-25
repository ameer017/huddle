import type { Metadata } from "next";
import Link from "next/link";
import { AppShell } from "@/components/shell/shell.app";
import { EmptyState } from "@/components/ui/ui.empty-state";
import { getInternationalization } from "@/internationalization/internationalization.server";
import { privateRobots } from "@/lib/lib.seo";

export async function generateMetadata(): Promise<Metadata> {
  const { t } = await getInternationalization();
  return { title: t("notFound.title"), robots: privateRobots };
}

export default async function NotFound() {
  const { t } = await getInternationalization();
  return (
    <AppShell>
      <div className="grid min-h-[50dvh] place-items-center">
        <EmptyState
          title={t("notFound.title")}
          description={t("notFound.description")}
          action={
            <Link href="/lobby" className="inline-flex h-11 items-center rounded-[var(--radius-control)] bg-accent-fill px-4 text-sm font-extrabold text-on-accent hover:bg-accent-fill-hover">
              {t("notFound.back")}
            </Link>
          }
        />
      </div>
    </AppShell>
  );
}
