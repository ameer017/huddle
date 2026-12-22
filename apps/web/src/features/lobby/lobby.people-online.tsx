"use client";

import { EmptyState } from "@/components/ui/ui.empty-state";
import { SectionHeader } from "@/components/ui/ui.section-header";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { lobbyPanel, lobbyPanelBody } from "./lobby.panel";

const ghostOpacity = [1, 0.85, 0.7, 0.56, 0.44, 0.33, 0.24, 0.16];

/**
 * Presence is not built yet (Phase 3), so this section never shows people or counts.
 * The dashed outlines are decoration, hidden from assistive tech.
 */
export function PeopleOnline() {
  const { t } = useInternationalization();
  return (
    <section aria-labelledby="people-online" className={lobbyPanel}>
      <SectionHeader id="people-online" title={t("lobby.people.title")} aside={<span className="text-[13px] font-semibold text-muted">{t("common.liveSoon")}</span>} />
      <div className={lobbyPanelBody}>
        <div aria-hidden="true" className="flex gap-2 overflow-hidden md:gap-2.5">
          {ghostOpacity.map((opacity, index) => (
            <span
              key={opacity}
              className={`size-11 shrink-0 rounded-full border-[1.5px] border-dashed border-line-strong bg-elevated md:size-12 ${index >= 6 ? "hidden md:block" : ""}`}
              style={{ opacity }}
            />
          ))}
        </div>
        <EmptyState
          align="start"
          title={t("lobby.people.emptyTitle")}
          description={t("lobby.people.emptyDescription")}
        />
      </div>
    </section>
  );
}
