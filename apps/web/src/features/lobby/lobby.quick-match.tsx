"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { Button } from "@/components/ui/ui.button";
import { Icon } from "@/components/ui/ui.icon";
import { activities, type ActivityId } from "@/features/activities/activities.catalog";
import { CustomMatchSheet } from "@/features/matchmaking/matchmaking.custom-sheet";
import { searchErrorText } from "@/features/matchmaking/matchmaking.errors";
import { MATCH_PATH_NEW } from "@/features/matchmaking/matchmaking.paths";
import { useStartMatch } from "@/features/matchmaking/matchmaking.use-match";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";

/** Quick Match: pick a game and join its queue, or open Custom match for a group size and language. */
export function QuickMatchCard() {
  const [picked, setPicked] = useState<ActivityId>("trivia");
  const [customOpen, setCustomOpen] = useState(false);
  const { t } = useInternationalization();
  const router = useRouter();
  const start = useStartMatch();
  const toSearch = () => router.push(MATCH_PATH_NEW);
  const find = () => start.mutate({ mode: "quick", activity: picked }, { onSuccess: toSearch });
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
        <div className="flex flex-col gap-2">
          <div className="grid grid-cols-[minmax(0,1fr)_auto] gap-2 md:max-w-[460px]">
            <Button variant="feature" size="lg" onClick={find} loading={start.isPending} aria-describedby="quick-match-note">
              <Icon name="bolt" size={19} strokeWidth={2.3} />
              {t("lobby.quickMatch.find")}
            </Button>
            <button
              type="button"
              onClick={() => setCustomOpen(true)}
              aria-haspopup="dialog"
              className="inline-flex h-13 items-center gap-2 rounded-2xl border border-cream/28 bg-cream/10 px-4 text-[15px] font-extrabold text-cream transition-colors hover:bg-cream/18"
            >
              <Icon name="sliders" size={17} strokeWidth={2.2} />
              {t("lobby.quickMatch.custom")}
            </button>
          </div>
          {start.isError ? (
            <p role="alert" className="rounded-[var(--radius-control)] bg-cream/12 px-3 py-2 text-[13px] font-semibold">
              {searchErrorText(start.error, t)}
            </p>
          ) : null}
          <p id="quick-match-note" className="text-[13px] opacity-90">
            {t("lobby.quickMatch.note")}
          </p>
        </div>
      </div>
      {customOpen ? <CustomMatchSheet open onClose={() => setCustomOpen(false)} initialActivity={picked} onStarted={toSearch} /> : null}
    </section>
  );
}
