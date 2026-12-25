"use client";

import Image from "next/image";
import { useCallback, useId, useState, type FormEvent } from "react";
import { Button } from "@/components/ui/ui.button";
import { Icon } from "@/components/ui/ui.icon";
import { Sheet } from "@/components/ui/ui.sheet";
import { activities, activityById, type ActivityId } from "@/features/activities/activities.catalog";
import { localeInfo, locales, type Locale } from "@/internationalization/internationalization.config";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { cx } from "@/lib/lib.cx";
import { searchErrorText } from "./matchmaking.errors";
import { useStartMatch } from "./matchmaking.use-match";

/** "Custom match": a game, a group size inside that game's range, and a language. */
export function CustomMatchSheet({ open, onClose, initialActivity, onStarted }: { open: boolean; onClose: () => void; initialActivity: ActivityId; onStarted: () => void }) {
  const { t, format, locale } = useInternationalization();
  const start = useStartMatch();
  const titleId = useId();
  const sizeId = useId();
  const [activityId, setActivityId] = useState<ActivityId>(initialActivity);
  const [size, setSize] = useState<number | null>(null);
  const [language, setLanguage] = useState<Locale>(locale);

  const activity = activityById(activityId);
  const { min, max } = activity.players;
  const groupSize = Math.min(max, Math.max(min, size ?? Math.min(max, Math.max(min, 4))));

  const { reset } = start;
  const close = useCallback(() => {
    reset();
    onClose();
  }, [reset, onClose]);

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (start.isPending) return;
    start.mutate({ mode: "custom", activity: activityId, groupSize, language }, { onSuccess: () => onStarted() });
  };

  const error = start.isError ? searchErrorText(start.error, t) : null;

  return (
    <Sheet open={open} onClose={close} labelledBy={titleId}>
      <form onSubmit={submit} noValidate className="flex flex-col gap-5 pb-4 md:pb-0">
        <div>
          <h2 id={titleId} className="text-xl font-extrabold tracking-[-0.015em] text-fg">
            {t("matchmaking.sheetTitle")}
          </h2>
          <p className="mt-1 text-sm text-muted">{t("matchmaking.sheetDescription")}</p>
        </div>

        <fieldset className="flex flex-col gap-2">
          <legend className="mb-2 text-sm font-bold text-fg">{t("matchmaking.game")}</legend>
          {activities.map((option) => {
            const on = option.id === activityId;
            return (
              <label
                key={option.id}
                className={cx(
                  "flex min-h-[60px] cursor-pointer items-center gap-3 rounded-[var(--radius-card)] border-[1.5px] p-2 pe-3.5 transition-colors has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-accent",
                  on ? "border-accent bg-accent-soft" : "border-line bg-bg hover:border-line-strong",
                )}
              >
                <input type="radio" name="match-game" value={option.id} checked={on} onChange={() => setActivityId(option.id)} className="sr-only" data-autofocus={on || undefined} />
                <Image src={option.art} alt="" width={44} height={44} className="size-11 shrink-0 rounded-xl object-cover" />
                <span className="flex min-w-0 flex-1 flex-col">
                  <span className="text-[15px] font-extrabold text-fg">{t(option.title)}</span>
                  <span className="text-[13px] text-muted">{t("matchmaking.playersRange", { min: option.players.min, max: option.players.max })}</span>
                </span>
                <span aria-hidden="true" className={cx("grid size-[22px] shrink-0 place-items-center rounded-full border-2", on ? "border-accent" : "border-line-strong")}>
                  {on ? <span className="size-2.5 rounded-full bg-accent" /> : null}
                </span>
              </label>
            );
          })}
        </fieldset>

        <div className="flex items-center justify-between gap-3">
          <div>
            <p id={sizeId} className="text-sm font-bold text-fg">
              {t("matchmaking.size")}
            </p>
            <p className="mt-0.5 text-[13px] text-muted">{t("matchmaking.sizeNote", { game: t(activity.title), min, max })}</p>
          </div>
          <div role="group" aria-labelledby={sizeId} className="flex shrink-0 items-center gap-1">
            <button
              type="button"
              onClick={() => setSize(Math.max(min, groupSize - 1))}
              disabled={groupSize <= min}
              aria-label={t("matchmaking.fewer")}
              className="grid size-11 place-items-center rounded-full border border-line bg-elevated text-fg disabled:opacity-40"
            >
              <Icon name="minus" size={18} strokeWidth={2.2} />
            </button>
            <output aria-live="polite" className="w-9 text-center text-lg font-extrabold tabular-nums text-fg">
              {format.number(groupSize)}
            </output>
            <button
              type="button"
              onClick={() => setSize(Math.min(max, groupSize + 1))}
              disabled={groupSize >= max}
              aria-label={t("matchmaking.more")}
              className="grid size-11 place-items-center rounded-full border border-line bg-elevated text-fg disabled:opacity-40"
            >
              <Icon name="plus" size={18} strokeWidth={2.2} />
            </button>
          </div>
        </div>

        <fieldset>
          <legend className="mb-2 text-sm font-bold text-fg">{t("matchmaking.language")}</legend>
          <div className="flex flex-wrap gap-2">
            {locales.map((code) => {
              const on = code === language;
              return (
                <label
                  key={code}
                  lang={code}
                  dir={localeInfo[code].dir}
                  className={cx(
                    "inline-flex h-11 cursor-pointer items-center rounded-full border-[1.5px] px-4 text-sm font-bold transition-colors has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-accent",
                    on ? "border-accent bg-accent-soft text-accent" : "border-line text-fg hover:border-line-strong",
                  )}
                >
                  <input type="radio" name="match-language" value={code} checked={on} onChange={() => setLanguage(code)} className="sr-only" />
                  {localeInfo[code].label}
                </label>
              );
            })}
          </div>
        </fieldset>

        {error ? (
          <p role="alert" className="rounded-[var(--radius-card)] bg-danger-soft p-3.5 text-sm font-semibold text-danger-fg">
            {error}
          </p>
        ) : null}

        <div className="flex flex-col gap-2.5 md:flex-row-reverse">
          <Button type="submit" size="lg" loading={start.isPending} className="md:flex-1">
            {t("matchmaking.submit")}
          </Button>
          <Button variant="secondary" size="lg" onClick={close} className="md:flex-1">
            {t("matchmaking.cancel")}
          </Button>
        </div>
      </form>
    </Sheet>
  );
}
