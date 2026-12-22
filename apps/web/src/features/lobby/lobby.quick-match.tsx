"use client";

import { useState } from "react";
import { SoonBadge } from "@/components/ui/ui.badge";
import { Button } from "@/components/ui/ui.button";
import { activities, type ActivityId } from "@/features/activities/activities.catalog";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";

/**
 * Quick Match entry point. Matchmaking arrives in Phase 4, so picking an activity works
 * but the match button is announced as not yet available instead of pretending to queue.
 */
export function QuickMatchCard() {
  const [picked, setPicked] = useState<ActivityId>("trivia");
  const { t } = useInternationalization();
  return (
    <section
      aria-labelledby="quick-match-title"
      className="flex flex-col gap-4 rounded-[var(--radius-feature)] border border-feature-line bg-slate p-5 text-cream shadow-feature md:flex-row md:flex-wrap md:items-center md:justify-between md:gap-6 md:px-8 md:py-7"
    >
      <div className="flex flex-col gap-1.5 md:flex-[1_1_320px] md:gap-2">
        <p className="text-xs font-extrabold uppercase tracking-[0.08em] opacity-85">{t("lobby.quickMatch.label")}</p>
        <h2 id="quick-match-title" className="max-w-[250px] text-[22px] font-extrabold leading-[1.2] tracking-[-0.02em] md:max-w-none md:text-[28px] md:leading-[1.15]">
          {t("lobby.quickMatch.title")}
        </h2>
        <p className="hidden text-[15px] opacity-90 md:block">{t("lobby.quickMatch.description")}</p>
      </div>

      <div className="flex flex-col gap-4 md:max-w-[460px] md:flex-[1_1_380px] md:gap-3">
        <div
          role="radiogroup"
          aria-label={t("lobby.quickMatch.pick")}
          className="scrollbar-none -mx-5 flex gap-2 overflow-x-auto px-5 md:mx-0 md:flex-wrap md:overflow-visible md:px-0"
        >
          {activities.map((activity) => {
            const on = picked === activity.id;
            return (
              <button
                key={activity.id}
                type="button"
                role="radio"
                aria-checked={on}
                onClick={() => setPicked(activity.id)}
                className={cx(
                  "h-10 shrink-0 rounded-full px-[15px] text-sm font-bold transition-colors",
                  on ? "bg-cream text-slate" : "bg-cream/12 text-cream hover:bg-cream/20",
                )}
              >
                {t(activity.title)}
              </button>
            );
          })}
        </div>
        <div className="flex flex-col gap-2 md:flex-row md:flex-wrap md:items-center md:gap-3.5">
          <Button variant="feature" size="lg" unavailable trailing={<SoonBadge tone="feature" />} aria-describedby="quick-match-note">
            {t("lobby.quickMatch.find")}
          </Button>
          <p id="quick-match-note" className="text-center text-[13px] opacity-90 md:text-start">
            {t("lobby.quickMatch.note")}
          </p>
        </div>
      </div>
    </section>
  );
}
