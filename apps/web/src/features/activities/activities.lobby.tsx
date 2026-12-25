"use client";

import Image from "next/image";
import { useId, useState, type FormEvent } from "react";
import { Button } from "@/components/ui/ui.button";
import { Icon } from "@/components/ui/ui.icon";
import { Sheet } from "@/components/ui/ui.sheet";
import { GuestAvatar } from "@/features/guest/guest.avatar";
import { useInternationalization } from "@/internationalization/internationalization.provider";
import { useQuery } from "@tanstack/react-query";
import { apiBaseUrl } from "@/lib/lib.config";
import { cx } from "@/lib/lib.cx";
import { activities, activityById, type ActivityId } from "./activities.catalog";
import { triviaCategoriesQueryOptions } from "./activities.queries";

type Seat = { publicId: string; nickname: string; avatarId: string };

/**
 * Before the first round: the game, how it plays, who's here, and Start.
 * With too few people, Start waits and says how many more are needed.
 */
export function ReadyPanel({
  activity,
  seats,
  canStart,
  starting,
  error,
  onStart,
}: {
  activity: ActivityId;
  seats: Seat[];
  canStart: boolean;
  starting: boolean;
  error: string | null;
  onStart: () => void;
}) {
  const { t } = useInternationalization();
  const game = activityById(activity);
  const name = t(game.title);
  const enough = seats.length >= game.players.min;
  const empty = Math.max(0, game.players.min - seats.length);
  return (
    <div className="flex flex-1 flex-col">
      <div className="flex flex-1 flex-col items-center justify-center gap-3.5 px-6 py-5 text-center md:mx-auto md:max-w-md">
        <Image src={game.art} alt="" placeholder="blur" sizes="100px" className="animate-bob size-25 rounded-[28px] bg-slate object-cover" />
        <h2 className="text-[27px] font-extrabold leading-tight tracking-[-0.025em] text-fg">{enough ? t("game.ready.title", { game: name }) : t("game.ready.needTitle")}</h2>
        <p className="text-[15px] leading-normal text-muted">
          {enough ? t("game.ready.body", { rounds: game.rounds }) : t("game.ready.needBody", { game: name, min: game.players.min })}
        </p>
        <ol className="flex w-full flex-col gap-2 text-start">
          {game.rules.map((rule, index) => (
            <li key={rule} className="flex items-start gap-2.5 rounded-[14px] border border-line bg-surface px-3 py-2.5 text-sm font-semibold leading-snug text-fg">
              <span aria-hidden="true" className="grid size-6 shrink-0 place-items-center rounded-lg bg-accent-soft text-[13px] font-extrabold text-accent">
                {index + 1}
              </span>
              {t(rule)}
            </li>
          ))}
        </ol>
        <div className="flex items-center gap-2.5">
          <span className="flex -space-x-2 rtl:space-x-reverse">
            {seats.map((seat) => (
              <GuestAvatar key={seat.publicId} avatarId={seat.avatarId} nickname={seat.nickname} size={32} decorative className="ring-2 ring-bg" />
            ))}
            {Array.from({ length: empty }, (_, index) => (
              <span key={index} aria-hidden="true" className="size-8 rounded-full border-2 border-dashed border-line-strong bg-bg ring-2 ring-bg" />
            ))}
          </span>
          <span className={cx("text-sm font-bold", enough ? "text-muted" : "text-warn-fg")}>{t("game.ready.here", { count: seats.length, min: game.players.min })}</span>
        </div>
      </div>
      <div className="flex flex-col gap-2 px-5 pb-4 md:mx-auto md:w-full md:max-w-md">
        {error ? (
          <p role="alert" className="rounded-[var(--radius-control)] bg-danger-soft px-3 py-2 text-center text-[13px] font-semibold text-danger-fg">
            {error}
          </p>
        ) : null}
        {canStart ? (
          <Button size="lg" onClick={onStart} loading={starting} unavailable={!enough}>
            {enough ? t("game.ready.start") : t("game.ready.waiting")}
          </Button>
        ) : null}
        <p className="text-center text-[13px] font-semibold text-muted">{canStart ? t("game.ready.anyone") : t("game.ready.waitHost")}</p>
      </div>
    </div>
  );
}

/**
 * A slim card above the chat when no game is on: the host (or anyone, in a matched room) can start one;
 * everyone else sees that the host picks.
 */
export function GameInvite({ title, body, action, onAction }: { title: string; body: string; action?: string; onAction?: () => void }) {
  return (
    <div className="flex items-center gap-3 border-b border-line bg-bg px-4 py-2.5 md:px-6">
      <span className="flex shrink-0 -space-x-3 rtl:space-x-reverse">
        {activities.map((activity) => (
          <Image key={activity.id} src={activity.art} alt="" sizes="34px" className="size-8.5 rounded-[11px] bg-slate object-cover ring-2 ring-bg" />
        ))}
      </span>
      <span className="min-w-0 flex-1">
        <span className="block truncate text-sm font-extrabold text-fg">{title}</span>
        <span className="block truncate text-[12px] font-semibold text-muted">{body}</span>
      </span>
      {action && onAction ? (
        <button type="button" onClick={onAction} className="h-10 shrink-0 rounded-full bg-accent-fill px-4 text-sm font-extrabold text-on-accent hover:bg-accent-fill-hover">
          {action}
        </button>
      ) : null}
    </div>
  );
}

/** The host picks a game (and a Trivia category). The first game picked stays the room's game. */
export function PickSheet({
  open,
  onClose,
  present,
  starting,
  error,
  onStart,
}: {
  open: boolean;
  onClose: () => void;
  present: number;
  starting: boolean;
  error: string | null;
  onStart: (input: { activity: ActivityId; category?: number }) => void;
}) {
  const { t } = useInternationalization();
  const titleId = useId();
  const [picked, setPicked] = useState<ActivityId>("trivia");
  const [category, setCategory] = useState("");
  const categories = useQuery({ ...triviaCategoriesQueryOptions(apiBaseUrl), enabled: open && picked === "trivia" });
  const enough = present >= activityById(picked).players.min;
  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (!enough || starting) return;
    onStart({ activity: picked, category: picked === "trivia" && category ? Number(category) : undefined });
  };
  return (
    <Sheet open={open} onClose={onClose} labelledBy={titleId}>
      <form onSubmit={submit} className="flex flex-col gap-4 pb-4 md:pb-0">
        <div>
          <h2 id={titleId} className="text-[22px] font-extrabold tracking-[-0.02em] text-fg">
            {t("game.pick.title")}
          </h2>
          <p className="mt-1 text-sm font-semibold text-muted">{t("game.pick.body")}</p>
        </div>
        <fieldset className="flex flex-col gap-2">
          <legend className="pb-2 text-sm font-extrabold text-fg">{t("game.pick.legend")}</legend>
          {activities.map((activity) => {
            const on = picked === activity.id;
            const fits = present >= activity.players.min;
            return (
              <button
                key={activity.id}
                type="button"
                role="radio"
                aria-checked={on}
                onClick={() => setPicked(activity.id)}
                className={cx("flex min-h-15.5 items-center gap-3 rounded-2xl border-[1.5px] py-2 pe-3.5 ps-2 text-start", on ? "border-accent bg-accent-soft" : "border-line bg-bg")}
              >
                <Image src={activity.art} alt="" sizes="44px" className="size-11 shrink-0 rounded-xl bg-slate object-cover" />
                <span className="flex min-w-0 flex-1 flex-col">
                  <span className="text-[15px] font-extrabold text-fg">{t(activity.title)}</span>
                  <span className={cx("text-[13px] font-semibold", fits ? "text-muted" : "text-warn-fg")}>
                    {fits ? t("activities.players", { min: activity.players.min, max: activity.players.max }) : t("game.pick.needs", { min: activity.players.min })}
                  </span>
                </span>
                <span aria-hidden="true" className={cx("grid size-5.5 place-items-center rounded-full border-2", on ? "border-accent" : "border-line-strong")}>
                  {on ? <span className="size-2.5 rounded-full bg-accent" /> : null}
                </span>
              </button>
            );
          })}
        </fieldset>
        {picked === "trivia" ? (
          <div className="flex flex-col gap-1.5">
            <label htmlFor={`${titleId}-category`} className="text-sm font-extrabold text-fg">
              {t("game.pick.category")}
            </label>
            <select
              id={`${titleId}-category`}
              value={category}
              onChange={(event) => setCategory(event.target.value)}
              className="h-12 rounded-[var(--radius-control)] border-[1.5px] border-line bg-bg px-3 text-[15px] font-bold text-fg"
            >
              <option value="">{t("game.pick.anyCategory")}</option>
              {(categories.data ?? []).map((item) => (
                <option key={item.id} value={String(item.id)}>
                  {item.name}
                </option>
              ))}
            </select>
          </div>
        ) : null}
        {error ? (
          <p role="alert" className="rounded-[var(--radius-control)] bg-danger-soft px-3 py-2 text-[13px] font-semibold text-danger-fg">
            {error}
          </p>
        ) : null}
        <div className="grid grid-cols-2 gap-2">
          <Button type="button" variant="secondary" size="lg" onClick={onClose}>
            {t("game.pick.notNow")}
          </Button>
          <Button type="submit" size="lg" loading={starting} unavailable={!enough}>
            <Icon name="bolt" size={18} strokeWidth={2.3} />
            {t("game.pick.start")}
          </Button>
        </div>
      </form>
    </Sheet>
  );
}
