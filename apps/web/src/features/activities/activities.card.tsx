"use client";

import Image from "next/image";
import { useRouter } from "next/navigation";
import { Button } from "@/components/ui/ui.button";
import { Card } from "@/components/ui/ui.card";
import { Icon } from "@/components/ui/ui.icon";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import { MATCH_PATH_NEW } from "@/features/matchmaking/matchmaking.paths";
import { searchErrorText } from "@/features/matchmaking/matchmaking.errors";
import { useStartMatch } from "@/features/matchmaking/matchmaking.use-match";
import type { Activity } from "./activities.catalog";

const accentTile: Record<Activity["accent"], string> = {
  blue: "bg-accent-soft text-accent",
  terracotta: "bg-warm-soft text-warm-icon",
  sand: "bg-sand-soft text-sand-icon",
};

/** Player count and rounds, as small pills. */
function Facts({ activity }: { activity: Activity }) {
  const { t } = useInternationalization();
  return (
    <ul className="flex flex-wrap gap-1.5">
      {[t("activities.players", { min: activity.players.min, max: activity.players.max }), t("activities.rounds", { count: activity.rounds })].map((fact) => (
        <li key={fact} className="inline-flex h-7 items-center rounded-full bg-elevated px-2.5 text-[12px] font-bold text-muted">
          {fact}
        </li>
      ))}
    </ul>
  );
}

/**
 * A game, with how it plays. With `play`, it also has "Find a match", which joins Quick Match for this game.
 * The lobby rail shows the short version.
 */
export function ActivityCard({ activity, className, priority = false, play = false }: { activity: Activity; className?: string; priority?: boolean; play?: boolean }) {
  const { t } = useInternationalization();
  return (
    <Card as="article" className={cx("flex flex-col gap-3 p-4 md:gap-3.5 md:p-5", className)}>
      <Image
        src={activity.art}
        alt=""
        placeholder="blur"
        priority={priority}
        sizes="(min-width: 768px) 320px, 232px"
        className="aspect-video w-full rounded-xl bg-slate object-cover md:rounded-control"
      />
      <div className="flex items-center justify-between gap-2">
        <span className={cx("grid size-11.5 shrink-0 place-items-center rounded-[15px] md:size-12", accentTile[activity.accent])}>
          <Icon name={activity.icon} size={24} />
        </span>
        <Facts activity={activity} />
      </div>
      <div>
        <h3 className="text-base font-extrabold text-fg md:text-[17px]">{t(activity.title)}</h3>
        <p className="mt-1 text-[13px] leading-relaxed text-muted md:text-sm">{t(activity.description)}</p>
      </div>
      {play ? <PlayActions activity={activity} /> : null}
    </Card>
  );
}

function PlayActions({ activity }: { activity: Activity }) {
  const { t } = useInternationalization();
  const router = useRouter();
  const start = useStartMatch();
  return (
    <div className="mt-auto flex flex-col gap-3">
      <ol className="flex flex-col gap-1.5">
        {activity.rules.map((rule, index) => (
          <li key={rule} className="flex items-start gap-2 text-[13px] leading-snug text-fg">
            <span aria-hidden="true" className="grid size-5 shrink-0 place-items-center rounded-md bg-accent-soft text-[11px] font-extrabold text-accent">
              {index + 1}
            </span>
            {t(rule)}
          </li>
        ))}
      </ol>
      <Button onClick={() => start.mutate({ mode: "quick", activity: activity.id }, { onSuccess: () => router.push(MATCH_PATH_NEW) })} loading={start.isPending}>
        <Icon name="bolt" size={18} strokeWidth={2.3} />
        {t("activities.find")}
      </Button>
      {start.isError ? (
        <p role="alert" className="rounded-[var(--radius-control)] bg-danger-soft px-3 py-2 text-[13px] font-semibold text-danger-fg">
          {searchErrorText(start.error, t)}
        </p>
      ) : null}
    </div>
  );
}
