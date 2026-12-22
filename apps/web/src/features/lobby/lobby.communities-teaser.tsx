"use client";

import { SoonBadge } from "@/components/ui/ui.badge";
import { Card } from "@/components/ui/ui.card";
import { Icon } from "@/components/ui/ui.icon";
import { useInternationalization } from "@/internationalization/internationalization.provider";

export function CommunitiesTeaser() {
  const { t } = useInternationalization();
  return (
    <Card as="section" aria-labelledby="lobby-communities" className="flex items-center gap-3.5 p-4 md:hidden">
      <span className="grid size-[46px] shrink-0 place-items-center rounded-[15px] bg-elevated text-muted">
        <Icon name="communities" size={24} strokeWidth={1.8} />
      </span>
      <div className="min-w-0 flex-1">
        <h2 id="lobby-communities" className="text-[15px] font-extrabold text-fg">
          {t("lobby.communities.title")}
        </h2>
        <p className="mt-0.5 text-[13px] leading-snug text-muted">{t("lobby.communities.description")}</p>
      </div>
      <SoonBadge />
    </Card>
  );
}
